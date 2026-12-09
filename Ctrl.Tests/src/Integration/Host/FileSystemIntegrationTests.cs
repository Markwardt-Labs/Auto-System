namespace Markwardt.ControlScript.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
public sealed class FileSystemIntegrationTests : IDisposable
{
    public FileSystemIntegrationTests()
        => context = fixture.Context();

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext context;

    public void Dispose()
        => fixture.Dispose();

    private Task<ScriptValue> Call(string name, params ScriptValue[] arguments)
        => fixture.Call(context, "FileSystem", name, arguments);

    private string Path(string relative)
        => fixture.Folder.Combine("work", relative);

    [Fact]
    public async Task WriteTextCreatesParentsAtomicallyWithPrivateMode()
    {
        string path = Path("a/b/c.txt");
        await Call("WriteText", V.S(path), V.S("hello"));
        Assert.Equal("hello", await File.ReadAllTextAsync(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
        Assert.Empty(Directory.GetFiles(System.IO.Path.GetDirectoryName(path)!, ".*"));
    }

    [Fact]
    public async Task OverwritingKeepsTheModeOfAnExistingFile()
    {
        string path = fixture.Folder.Write("work/shared.txt", "old");
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead);
        await Call("WriteText", V.S(path), V.S("new"));
        Assert.Equal("new", await File.ReadAllTextAsync(path));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead, File.GetUnixFileMode(path));
    }

    [Fact]
    public async Task RelativePathsResolveAgainstTheWorkingDirectory()
    {
        await Call("WriteText", V.S("relative.txt"), V.S("x"));
        Assert.True(File.Exists(Path("relative.txt")));
        V.Eq(V.S("x"), await Call("ReadText", V.S("relative.txt")));
    }

    [Fact]
    public async Task WritingDoesNotFollowAFinalSymbolicLink()
    {
        string target = fixture.Folder.Write("work/target.txt", "keep");
        string link = Path("link.txt");
        File.CreateSymbolicLink(link, target);
        await Call("WriteText", V.S(link), V.S("replaced"));
        Assert.Equal("keep", await File.ReadAllTextAsync(target));
        Assert.Equal("replaced", await File.ReadAllTextAsync(link));
        Assert.Null(new FileInfo(link).LinkTarget);

        File.Delete(link);
        File.CreateSymbolicLink(link, target);
        ScriptException exception = await V.ThrowsTask("InputOutputError", async () => await Call("AppendText", V.S(link), V.S("more")));
        Assert.Equal(link, ((MapValue)exception.Error.Data).Get("Path").ToText());
        Assert.Equal("append to", ((MapValue)exception.Error.Data).Get("Operation").ToText());
        Assert.Equal("keep", await File.ReadAllTextAsync(target));
    }

    [Fact]
    public async Task AppendCreatesTheFileAndAddsText()
    {
        string path = Path("log/out.txt");
        await Call("AppendText", V.S(path), V.S("one\n"));
        await Call("AppendText", V.S(path), V.S("two\r\n"));
        V.Eq(V.Strings("one", "two"), await Call("ReadLines", V.S(path)));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
    }

    [Fact]
    public async Task BytesRoundTrip()
    {
        string path = Path("data.bin");
        await Call("WriteBytes", V.S(path), new BytesValue(new byte[] { 0, 1, 2, 255 }));
        BytesValue bytes = Assert.IsType<BytesValue>(await Call("ReadBytes", V.S(path)));
        Assert.Equal(new byte[] { 0, 1, 2, 255 }, bytes.Data.ToArray());
    }

    [Fact]
    public async Task MissingFilesThrowInputOutputErrorWithPathAndOperation()
    {
        string path = Path("nothing.txt");
        ScriptException exception = await V.ThrowsTask("InputOutputError", async () => await Call("ReadText", V.S(path)));
        MapValue data = Assert.IsType<MapValue>(exception.Error.Data);
        V.Eq(V.S(path), data.Get("Path"));
        V.Eq(V.S("read"), data.Get("Operation"));
        Assert.Contains(path, exception.Message);
    }

    [Fact]
    public async Task ExistsAndKindTests()
    {
        string file = fixture.Folder.Write("work/f.txt", "x");
        V.Eq(V.B(true), await Call("Exists", V.S(file)));
        V.Eq(V.B(true), await Call("IsFile", V.S(file)));
        V.Eq(V.B(false), await Call("IsDirectory", V.S(file)));
        V.Eq(V.B(true), await Call("IsDirectory", V.S(Path(""))));
        V.Eq(V.B(false), await Call("Exists", V.S(Path("zzz"))));
    }

    [Fact]
    public async Task ListDirectoryIsSortedIncludesHiddenAndDoesNotFollowLinks()
    {
        fixture.Folder.Write("work/list/b.txt", "bb");
        fixture.Folder.Write("work/list/.hidden", "h");
        fixture.Folder.Write("work/list/sub/inner.txt", "i");
        Directory.CreateDirectory(Path("list/elsewhere"));
        fixture.Folder.Write("work/list/elsewhere/deep.txt", "d");
        File.CreateSymbolicLink(Path("list/z-link"), Path("list/elsewhere"));
        ListValue shallow = Assert.IsType<ListValue>(await Call("ListDirectory", V.S(Path("list"))));
        string[] names = [.. shallow.Items.Cast<RecordValue>().Select(entry => entry.Get("Name").ToText())];
        Assert.Equal([".hidden", "b.txt", "elsewhere", "sub", "z-link"], names);
        RecordValue file = shallow.Items.Cast<RecordValue>().First(entry => entry.Get("Name").ToText() == "b.txt");
        V.Eq(V.B(true), file.Get("IsFile"));
        V.Eq(V.I(2), file.Get("Size"));
        V.Eq(V.S(Path("list/b.txt")), file.Get("Path"));
        Assert.True(((IntegerValue)file.Get("Modified")).Value > 1_600_000_000_000);
        RecordValue link = shallow.Items.Cast<RecordValue>().First(entry => entry.Get("Name").ToText() == "z-link");
        V.Eq(V.B(true), link.Get("IsSymbolicLink"));

        ListValue deep = Assert.IsType<ListValue>(await Call("ListDirectory", V.S(Path("list")), V.B(true)));
        string[] paths = [.. deep.Items.Cast<RecordValue>().Select(entry => entry.Get("Path").ToText())];
        Assert.Equal(paths.Order(StringComparer.Ordinal), paths);
        Assert.Contains(Path("list/sub/inner.txt"), paths);
        Assert.Contains(Path("list/elsewhere/deep.txt"), paths);
        Assert.DoesNotContain(Path("list/z-link/deep.txt"), paths);
    }

    [Fact]
    public async Task ListingAnUnreadableOrMissingDirectoryThrows()
        => await V.ThrowsTask("InputOutputError", async () => await Call("ListDirectory", V.S(Path("missing"))));

    [Fact]
    public async Task GlobFollowsTheSpecifiedStarRules()
    {
        fixture.Folder.Write("work/g/a.log", "");
        fixture.Folder.Write("work/g/b.txt", "");
        fixture.Folder.Write("work/g/sub/c.log", "");
        fixture.Folder.Write("work/g/sub/deeper/d.log", "");
        string root = Path("g");
        V.Eq(V.Strings(root + "/a.log", root + "/sub/c.log", root + "/sub/deeper/d.log"), await Call("Glob", V.S("**/*.log"), V.S(root)));
        V.Eq(V.Strings(root + "/a.log"), await Call("Glob", V.S("*.log"), V.S(root)));
        V.Eq(V.Strings(root + "/sub/c.log"), await Call("Glob", V.S("sub/*.log"), V.S(root)));
        V.Eq(V.Strings(root + "/b.txt"), await Call("Glob", V.S("?.txt"), V.S(root)));
        V.Eq(V.Strings(root + "/sub"), await Call("Glob", V.S("**/s*"), V.S(root), V.B(true)));
    }

    [Fact]
    public async Task GetInformationReturnsAnEntryOrNull()
    {
        string file = fixture.Folder.Write("work/info.txt", "12345");
        RecordValue entry = Assert.IsType<RecordValue>(await Call("GetInformation", V.S(file)));
        V.Eq(V.I(5), entry.Get("Size"));
        V.Eq(V.B(true), entry.Get("IsFile"));
        V.Eq(V.Null, await Call("GetInformation", V.S(Path("nope"))));
    }

    [Fact]
    public async Task CreateDirectoryIsIdempotent()
    {
        await Call("CreateDirectory", V.S(Path("x/y/z")));
        await Call("CreateDirectory", V.S(Path("x/y/z")));
        Assert.True(Directory.Exists(Path("x/y/z")));
    }

    [Fact]
    public async Task RemoveRefusesANonEmptyDirectoryUnlessRecursive()
    {
        fixture.Folder.Write("work/rm/a.txt", "");
        await V.ThrowsTask("InputOutputError", async () => await Call("Remove", V.S(Path("rm"))));
        await Call("Remove", V.S(Path("rm/a.txt")));
        await Call("Remove", V.S(Path("rm")));
        Assert.False(Directory.Exists(Path("rm")));
        fixture.Folder.Write("work/rm2/sub/a.txt", "");
        await Call("Remove", V.S(Path("rm2")), V.B(true));
        Assert.False(Directory.Exists(Path("rm2")));
        await V.ThrowsTask("InputOutputError", async () => await Call("Remove", V.S(Path("never-existed"))));
    }

    [Fact]
    public async Task RemovingASymbolicLinkLeavesItsTarget()
    {
        string target = fixture.Folder.Write("work/keep/file.txt", "x");
        string link = Path("keep-link");
        Directory.CreateSymbolicLink(link, Path("keep"));
        await Call("Remove", V.S(link), V.B(true));
        Assert.True(File.Exists(target));
        Assert.False(Directory.Exists(link));
    }

    [Fact]
    public async Task MoveToTrashFollowsTheFreedesktopLayout()
    {
        string file = fixture.Folder.Write("work/trash me.txt", "bye");
        await Call("MoveToTrash", V.S(file));
        Assert.False(File.Exists(file));
        string trash = fixture.Folder.Combine("home", ".local", "share", "Trash");
        Assert.Equal("bye", await File.ReadAllTextAsync(System.IO.Path.Combine(trash, "files", "trash me.txt")));
        string info = await File.ReadAllTextAsync(System.IO.Path.Combine(trash, "info", "trash me.txt.trashinfo"));
        Assert.StartsWith("[Trash Info]\nPath=", info, StringComparison.Ordinal);
        Assert.Contains("trash%20me.txt", info, StringComparison.Ordinal);
        Assert.Matches(@"DeletionDate=\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}", info);

        string again = fixture.Folder.Write("work/trash me.txt", "second");
        await Call("MoveToTrash", V.S(again));
        Assert.Equal("second", await File.ReadAllTextAsync(System.IO.Path.Combine(trash, "files", "trash me.txt.2")));
    }

    [Fact]
    public async Task CopyHandlesFilesFoldersExcludesAndOverwrite()
    {
        string source = fixture.Folder.Write("work/src/keep.txt", "k");
        fixture.Folder.Write("work/src/skip.log", "s");
        fixture.Folder.Write("work/src/sub/inner.txt", "i");
        fixture.Folder.Write("work/src/build/out.bin", "o");
        File.SetLastWriteTimeUtc(source, new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc));
        File.SetUnixFileMode(source, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        await Call("Copy", V.S(Path("src")), V.S(Path("dest/copy")), V.B(false), V.Strings("*.log", "build"));
        Assert.True(File.Exists(Path("dest/copy/keep.txt")));
        Assert.True(File.Exists(Path("dest/copy/sub/inner.txt")));
        Assert.False(File.Exists(Path("dest/copy/skip.log")));
        Assert.False(Directory.Exists(Path("dest/copy/build")));
        Assert.Equal(new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc), File.GetLastWriteTimeUtc(Path("dest/copy/keep.txt")));
        Assert.Equal(File.GetUnixFileMode(source), File.GetUnixFileMode(Path("dest/copy/keep.txt")));

        await V.ThrowsTask("InputOutputError", async () => await Call("Copy", V.S(Path("src")), V.S(Path("dest/copy"))));
        File.WriteAllText(source, "changed");
        await Call("Copy", V.S(Path("src")), V.S(Path("dest/copy")), V.B(true));
        Assert.Equal("changed", await File.ReadAllTextAsync(Path("dest/copy/keep.txt")));
        await Call("Copy", V.S(source), V.S(Path("single/file.txt")));
        Assert.Equal("changed", await File.ReadAllTextAsync(Path("single/file.txt")));
        await V.ThrowsTask("InputOutputError", async () => await Call("Copy", V.S(Path("src")), V.S(Path("src/inside"))));
    }

    [Fact]
    public async Task MoveRefusesAnExistingDestination()
    {
        string source = fixture.Folder.Write("work/m/a.txt", "a");
        fixture.Folder.Write("work/m/b.txt", "b");
        await V.ThrowsTask("InputOutputError", async () => await Call("Move", V.S(source), V.S(Path("m/b.txt"))));
        await Call("Move", V.S(source), V.S(Path("m/new/place/c.txt")));
        Assert.False(File.Exists(source));
        Assert.Equal("a", await File.ReadAllTextAsync(Path("m/new/place/c.txt")));
        await Call("Move", V.S(Path("m/new")), V.S(Path("m/renamed")));
        Assert.True(File.Exists(Path("m/renamed/place/c.txt")));
    }

    [Fact]
    public async Task TemporaryDirectoriesAreRemovedWhenTheInstanceStops()
    {
        string path = ((StringValue)await Call("CreateTemporaryDirectory")).Text;
        Assert.True(Directory.Exists(path));
        Assert.Empty(Directory.GetFileSystemEntries(path));
        await File.WriteAllTextAsync(System.IO.Path.Combine(path, "x"), "x");
        await context.Stop();
        Assert.False(Directory.Exists(path));
    }

    [Fact]
    public async Task WatchDeliversCoalescedChanges()
    {
        string folder = Path("watched");
        Directory.CreateDirectory(folder);
        StreamHandle stream = Assert.IsType<StreamHandle>(await Call("Watch", V.S(folder)));
        string file = System.IO.Path.Combine(folder, "new.txt");
        await File.WriteAllTextAsync(file, "1");
        await File.AppendAllTextAsync(file, "2");
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        List<RecordValue> changes = [];
        RecordValue change = (RecordValue)(await stream.Next(timeout.Token))!;
        changes.Add(change);
        Assert.Equal("Created", ((EnumerationMember)change.Get("Kind")).Name);
        V.Eq(V.S(file), change.Get("Path"));
        File.Delete(file);
        while (true)
        {
            RecordValue next = (RecordValue)(await stream.Next(timeout.Token))!;
            if (((EnumerationMember)next.Get("Kind")).Name == "Deleted")
            {
                break;
            }
        }

        await stream.Close();
        V.Eq(V.Null, (ScriptValue?)await stream.Next(timeout.Token) ?? V.Null);
    }

    [Fact]
    public async Task DataFormatFilesReadAndWrite()
    {
        string path = Path("data.json");
        await fixture.Call(context, "Json", "WriteFile", V.S(path), V.M(("name", V.S("x")), ("count", V.I(2))));
        Assert.Equal("{\n  \"name\": \"x\",\n  \"count\": 2\n}\n", await File.ReadAllTextAsync(path));
        V.Eq(V.M(("name", V.S("x")), ("count", V.I(2))), await fixture.Call(context, "Json", "ReadFile", V.S(path)));
        await fixture.Call(context, "Yaml", "WriteFile", V.S(Path("d.yaml")), V.M(("a", V.I(1))));
        V.Eq(V.M(("a", V.I(1))), await fixture.Call(context, "Yaml", "ReadFile", V.S(Path("d.yaml"))));
        await fixture.Call(context, "Toml", "WriteFile", V.S(Path("d.toml")), V.M(("a", V.I(1))));
        V.Eq(V.M(("a", V.I(1))), await fixture.Call(context, "Toml", "ReadFile", V.S(Path("d.toml"))));
        await fixture.Call(context, "Csv", "WriteFile", V.S(Path("d.csv")), V.L(V.M(("a", V.S("1")), ("b", V.S("2")))));
        V.Eq(V.L(V.M(("a", V.S("1")), ("b", V.S("2")))), await fixture.Call(context, "Csv", "ReadFile", V.S(Path("d.csv"))));
        RecordValue element = (RecordValue)await fixture.Call(context, "Xml", "Parse", V.S("<a x=\"1\"><b>t</b></a>"));
        await fixture.Call(context, "Xml", "WriteFile", V.S(Path("d.xml")), element);
        V.Eq(element, await fixture.Call(context, "Xml", "ReadFile", V.S(Path("d.xml"))));
        fixture.Folder.Write("work/bad.json", "{ nope");
        await V.ThrowsTask("ParseError", async () => await fixture.Call(context, "Json", "ReadFile", V.S(Path("bad.json"))));
    }

    [Fact]
    public async Task HashComputeFileMatchesHashCompute()
    {
        string file = fixture.Folder.Write("work/h.txt", "hello");
        ScriptValue expected = await fixture.Call(context, "Hash", "Compute", V.S("hello"));
        V.Eq(expected, await fixture.Call(context, "Hash", "ComputeFile", V.S(file)));
        V.Eq(await fixture.Call(context, "Hash", "Compute", V.S("hello"), BuiltinEnumerations.HashAlgorithm.Member("Sha1")), await fixture.Call(context, "Hash", "ComputeFile", V.S(file), BuiltinEnumerations.HashAlgorithm.Member("Sha1")));
    }

    [Fact]
    public async Task PathWithinResolvesLinksThroughTheInstancePathContext()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        new CoreLibraries(new ValueOperations(registry), new SystemClock(), fixture.Services.Output, fixture.Services.PathContext).Register(registry);
        string outside = fixture.Folder.Write("outside/secret.txt", "s");
        Directory.CreateDirectory(Path("jail"));
        Directory.CreateSymbolicLink(Path("jail/escape"), fixture.Folder.Combine("outside"));
        BuiltinFunction within = registry.FindFunction("Path", "Within")!;
        using IDisposable scope = fixture.Services.Accessor.Enter(context);
        V.Eq(V.S(Path("jail/ok.txt")), await within.Invoke(null, CallArguments.Of(V.S(Path("jail")), V.S("ok.txt"))));
        V.Throws("ValueError", () => within.Invoke(null, CallArguments.Of(V.S(Path("jail")), V.S("escape/secret.txt"))).AsTask().GetAwaiter().GetResult());
        Assert.True(File.Exists(outside));
        BuiltinFunction absolute = registry.FindFunction("Path", "Absolute")!;
        V.Eq(V.S(Path("rel/x")), await absolute.Invoke(null, CallArguments.Of(V.S("rel/./y/../x"))));
    }

    [Fact]
    public async Task CallsFailWithPermissionErrorWithoutTheDeclaredPermission()
    {
        IInstanceContext limited = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles" } }, "limited");
        string file = fixture.Folder.Write("work/p.txt", "x");
        V.Eq(V.S("x"), await fixture.Call(limited, "FileSystem", "ReadText", V.S(file)));
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "FileSystem", "WriteText", V.S(file), V.S("y")));
        Assert.Contains("WriteFiles", exception.Message);
        IInstanceContext none = fixture.Context(new PermissionGrant { Permissions = new HashSet<string>() }, "none");
        ScriptException read = await V.ThrowsTask("PermissionError", async () => await fixture.Call(none, "FileSystem", "ReadText", V.S(file)));
        Assert.Contains("ReadFiles", read.Message);
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(none, "Json", "ReadFile", V.S(file)));
        Assert.Equal("x", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task ProtectedLocationsNeedShellAndCtrlFilesNeedRunScripts()
    {
        HashSet<string> files = ["ReadFiles", "WriteFiles"];
        IInstanceContext limited = fixture.Context(new PermissionGrant { Permissions = files }, "files");
        string bashrc = System.IO.Path.Combine(fixture.Home, ".bashrc");
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "FileSystem", "WriteText", V.S(bashrc), V.S("evil")));
        Assert.Contains("Shell", exception.Message);
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "FileSystem", "WriteText", V.S(System.IO.Path.Combine(fixture.Home, ".config", "autostart", "x.desktop")), V.S("[Desktop Entry]")));
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "FileSystem", "WriteText", V.S(System.IO.Path.Combine(fixture.Home, ".config", "ctrl", "config.json")), V.S("{}")));
        ScriptException script = await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "FileSystem", "WriteText", V.S(Path("tool.ctrl")), V.S("Print(1)")));
        Assert.Contains("RunScripts", script.Message);
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "Json", "WriteFile", V.S(Path("tool.ctrl")), V.Null));
        Directory.CreateDirectory(System.IO.Path.Combine(fixture.Home, ".ssh"));
        File.WriteAllText(System.IO.Path.Combine(fixture.Home, ".ssh", "id_rsa"), "key");
        ScriptException ssh = await V.ThrowsTask("PermissionError", async () => await fixture.Call(limited, "FileSystem", "ReadText", V.S(System.IO.Path.Combine(fixture.Home, ".ssh", "id_rsa"))));
        Assert.Contains("Shell", ssh.Message);
        Assert.False(File.Exists(bashrc));

        IInstanceContext everything = fixture.Context(new PermissionGrant(), "all");
        await fixture.Call(everything, "FileSystem", "WriteText", V.S(bashrc), V.S("export A=1"));
        Assert.Equal("export A=1", await File.ReadAllTextAsync(bashrc));
        await fixture.Call(everything, "FileSystem", "WriteText", V.S(Path("tool.ctrl")), V.S("Print(1)"));
    }

    [Fact]
    public async Task PathsLimitFileAccessIncludingThroughSymbolicLinks()
    {
        string allowed = fixture.Folder.Combine("work", "allowed");
        string outside = fixture.Folder.Write("work/outside/secret.txt", "s");
        Directory.CreateDirectory(allowed);
        File.CreateSymbolicLink(System.IO.Path.Combine(allowed, "link.txt"), outside);
        IInstanceContext scoped = fixture.Context(new PermissionGrant { Paths = [allowed] }, "scoped");
        await fixture.Call(scoped, "FileSystem", "WriteText", V.S(System.IO.Path.Combine(allowed, "in.txt")), V.S("ok"));
        V.Eq(V.S("ok"), await fixture.Call(scoped, "FileSystem", "ReadText", V.S(System.IO.Path.Combine(allowed, "in.txt"))));
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(scoped, "FileSystem", "ReadText", V.S(outside)));
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(scoped, "FileSystem", "ReadText", V.S(System.IO.Path.Combine(allowed, "link.txt"))));
        await V.ThrowsTask("PermissionError", async () => await fixture.Call(scoped, "FileSystem", "WriteText", V.S(System.IO.Path.Combine(allowed, "..", "escaped.txt")), V.S("no")));
        Assert.False(File.Exists(fixture.Folder.Combine("work", "escaped.txt")));
    }
}
