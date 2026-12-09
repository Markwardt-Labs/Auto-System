#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript.Tests;

public sealed class TrustStoreTests : IDisposable
{
    public TrustStoreTests()
    {
        Directory.CreateDirectory(Home);
        File.SetUnixFileMode(Home, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private readonly TemporaryFolder folder = new();
    private readonly IPermissionCatalog catalog = new PermissionCatalog();

    private string Home => folder.Combine("home");

    private IRuntimeFolders Folders => new SystemRuntimeFolders(name => name switch
    {
        "HOME" => Home,
        "XDG_CONFIG_HOME" => Path.Combine(Home, ".config"),
        "XDG_STATE_HOME" => Path.Combine(Home, ".state"),
        _ => null,
    });

    private ITrustStore Create(string runtime = "default")
        => new TrustStore(Folders, runtime, catalog);

    private string TrustFile(string name = "trust.json")
        => Path.Combine(Home, ".state", "ctrl", name);

    private string Directory0700(string name)
    {
        string path = folder.Combine(name);
        Directory.CreateDirectory(path);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private void Config(string json)
    {
        string path = Path.Combine(Home, ".config", "ctrl", "config.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, json);
    }

    private TrustRecord Record(string hash, string path = "/a.ctrl", params string[] permissions)
        => new() { Hash = hash, Path = path, ApprovedAt = new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero), Permissions = permissions.Length == 0 ? null : permissions };

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public void AnEmptyStoreHasNothing()
    {
        ITrustStore store = Create();
        Assert.Empty(store.Records);
        Assert.Empty(store.Directories);
        Assert.Null(store.Find("x"));
    }

    [Fact]
    public async Task AddedRecordsAreFoundByHashAndPath()
    {
        ITrustStore store = Create();
        await store.Add([Record("h1", "/a.ctrl"), Record("h2", "/b.ctrl")]);
        Assert.Equal("/b.ctrl", store.Find("h2")!.Path);
        Assert.Equal("h1", store.FindByPath("/a.ctrl")!.Hash);
        Assert.Null(store.FindByPath("/c.ctrl"));
    }

    [Fact]
    public async Task AddingTheSameHashReplacesTheRecord()
    {
        ITrustStore store = Create();
        await store.Add([Record("h1", "/a.ctrl")]);
        await store.Add([Record("h1", "/b.ctrl", "Power")]);
        TrustRecord record = Assert.Single(store.Records);
        Assert.Equal("/b.ctrl", record.Path);
        Assert.Equal(["Power"], record.Permissions);
    }

    [Fact]
    public async Task RecordsSurviveANewStore()
    {
        await Create().Add([Record("h1"), Record("h2", "/x.ctrl", "Shell")]);
        ITrustStore reloaded = Create();
        Assert.Equal(["h1", "h2"], reloaded.Records.Select(record => record.Hash));
        Assert.Equal(["Shell"], reloaded.Find("h2")!.Permissions);
        Assert.Equal(new DateTimeOffset(2026, 11, 21, 9, 0, 0, TimeSpan.Zero), reloaded.Find("h1")!.ApprovedAt);
    }

    [Fact]
    public async Task TheFileIsPrivateAndInAPrivateFolder()
    {
        await Create().Add([Record("h1")]);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(TrustFile()));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.GetDirectoryName(TrustFile())!));
    }

    [Fact]
    public async Task NamedRuntimesUseTheirOwnFile()
    {
        await Create("agent").Add([Record("h1")]);
        Assert.True(File.Exists(TrustFile("trust-agent.json")));
        Assert.False(File.Exists(TrustFile()));
        Assert.Empty(Create().Records);
    }

    [Fact]
    public async Task EditsToTheFileAfterLoadingAreIgnored()
    {
        ITrustStore store = Create();
        await store.Add([Record("h1")]);
        File.WriteAllText(TrustFile(), "{\"records\":[{\"hash\":\"evil\",\"path\":\"/x\"}]}");
        Assert.Null(store.Find("evil"));
        Assert.NotNull(store.Find("h1"));
    }

    [Fact]
    public void ACorruptFileGivesAnEmptyStore()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(TrustFile())!);
        File.WriteAllText(TrustFile(), "{ not json");
        Assert.Empty(Create().Records);
    }

    [Fact]
    public async Task RemoveWorksByHashPrefixAndPath()
    {
        ITrustStore store = Create();
        await store.Add([Record("abcdef123456", "/a.ctrl"), Record("fedcba654321", "/b.ctrl"), Record("0123456789ab", "/c.ctrl")]);
        Assert.Equal(1, await store.Remove("abcdef123456"));
        Assert.Equal(1, await store.Remove("/b.ctrl"));
        Assert.Equal(1, await store.Remove("01234567"));
        Assert.Empty(store.Records);
        Assert.Equal(0, await store.Remove("nothing"));
    }

    [Fact]
    public async Task ShortPrefixesDoNotRemoveAnything()
    {
        ITrustStore store = Create();
        await store.Add([Record("abcdef123456")]);
        Assert.Equal(0, await store.Remove("abc"));
        Assert.Single(store.Records);
    }

    [Fact]
    public void ConfigurationDirectoriesAreReadWithTheDefaultCeiling()
    {
        string trusted = Directory0700("scripts");
        Config($"{{\"trustedDirs\":[{{\"path\":{JsonSerializer.Serialize(trusted)}}}]}}");
        TrustedDirectory directory = Assert.Single(Create().Directories);
        Assert.Equal(trusted, directory.Path);
        Assert.Equal(["Network", "ReadFiles"], directory.MaximumPermissions.Order());
    }

    [Fact]
    public void ConfigurationDirectoriesCarryTheirCeiling()
    {
        string trusted = Directory0700("scripts");
        Config($"{{\"trustedDirs\":[{{\"path\":{JsonSerializer.Serialize(trusted)},\"maximumPermissions\":[\"Shell\",\"Bogus\"]}}]}}");
        Assert.Equal(["Shell"], Create().Directories.Single().MaximumPermissions);
    }

    [Fact]
    public void TildeExpandsToTheHomeFolder()
    {
        string trusted = Path.Combine(Home, "scripts");
        Directory.CreateDirectory(trusted);
        File.SetUnixFileMode(trusted, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Config("{\"trustedDirs\":[{\"path\":\"~/scripts\"}]}");
        Assert.Equal(trusted, Create().Directories.Single().Path);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/tmp")]
    public void DangerousDirectoriesAreRejected(string path)
        => Assert.False(Create().IsAcceptableDirectory(path));

    [Fact]
    public void TheHomeFolderItselfIsRejected()
        => Assert.False(Create().IsAcceptableDirectory(Home));

    [Fact]
    public void AMissingDirectoryIsRejected()
        => Assert.False(Create().IsAcceptableDirectory(folder.Combine("missing")));

    [Fact]
    public void AGroupWritableDirectoryIsRejected()
    {
        string path = Directory0700("loose");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupWrite);
        Assert.False(Create().IsAcceptableDirectory(path));
    }

    [Fact]
    public void AWorldWritableDirectoryIsRejected()
    {
        string path = Directory0700("open");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.OtherWrite);
        Assert.False(Create().IsAcceptableDirectory(path));
    }

    [Fact]
    public void ASymbolicLinkIsRejected()
    {
        string target = Directory0700("real");
        string link = folder.Combine("link");
        Directory.CreateSymbolicLink(link, target);
        Assert.False(Create().IsAcceptableDirectory(link));
    }

    [Fact]
    public void APrivateDirectoryIsAccepted()
        => Assert.True(Create().IsAcceptableDirectory(Directory0700("fine")));

    [Fact]
    public void RejectedConfigurationEntriesAreDropped()
    {
        string good = Directory0700("good");
        Config($"{{\"trustedDirs\":[{{\"path\":\"/tmp\"}},{{\"path\":{JsonSerializer.Serialize(good)}}},{{\"nopath\":1}},5]}}");
        Assert.Equal([good], Create().Directories.Select(directory => directory.Path));
    }

    [Fact]
    public async Task ApprovedDirectoriesArePersistedButConfigurationOnesAreNot()
    {
        string configured = Directory0700("configured");
        string approved = Directory0700("approved");
        Config($"{{\"trustedDirs\":[{{\"path\":{JsonSerializer.Serialize(configured)}}}]}}");
        ITrustStore store = Create();
        await store.AddDirectory(new TrustedDirectory { Path = approved, MaximumPermissions = ["Network"] });
        string saved = await File.ReadAllTextAsync(TrustFile());
        Assert.Contains(approved, saved);
        Assert.DoesNotContain(configured, saved);
        Assert.Equal(2, Create().Directories.Count);
    }

    [Fact]
    public async Task RemovingAnApprovedDirectoryWorksButAConfiguredOneStays()
    {
        string configured = Directory0700("configured");
        string approved = Directory0700("approved");
        Config($"{{\"trustedDirs\":[{{\"path\":{JsonSerializer.Serialize(configured)}}}]}}");
        ITrustStore store = Create();
        await store.AddDirectory(new TrustedDirectory { Path = approved, MaximumPermissions = ["Network"] });
        Assert.Equal(1, await store.Remove(approved));
        Assert.Equal(0, await store.Remove(configured));
        Assert.Equal([configured], store.Directories.Select(directory => directory.Path));
    }
}
