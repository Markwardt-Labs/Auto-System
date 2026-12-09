namespace Markwardt.ControlScript.Tests;

[System.Runtime.Versioning.SupportedOSPlatform("linux")]
[Trait("Category", "Slow")]
public sealed class DataStoreIntegrationTests : IDisposable
{
    public DataStoreIntegrationTests()
    {
        first = fixture.Context(name: "one", application: "Alpha");
        second = fixture.Context(name: "two", application: "Beta");
    }

    private readonly HostFixture fixture = new();
    private readonly IInstanceContext first;
    private readonly IInstanceContext second;

    public void Dispose()
        => fixture.Dispose();

    private Task<ScriptValue> Store(IInstanceContext context, string name, params ScriptValue[] arguments)
        => fixture.Call(context, "DataStore", name, arguments);

    private Task<ScriptValue> Store(string name, params ScriptValue[] arguments)
        => Store(first, name, arguments);

    private async Task<StoreChangeRecord> Next(StreamHandle stream)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(10));
        RecordValue record = (RecordValue)(await stream.Next(timeout.Token))!;
        return new StoreChangeRecord(record.Get("Key").ToText(), ((EnumerationMember)record.Get("Kind")).Name, record.Get("Value"), record.Get("Writer").ToText());
    }

    private sealed record StoreChangeRecord(string Key, string Kind, ScriptValue Value, string Writer);

    private async Task OutsideTheFlow(Func<Task> work)
    {
        Task task;
        using (ExecutionContext.SuppressFlow())
        {
            task = Task.Run(work);
        }

        await task;
    }

    private ScriptValue Increment(ScriptValue[] arguments)
        => V.I(((IntegerValue)arguments[0]).Value + 1);

    [Fact]
    public async Task ValuesRoundTripAcrossInstancesAndTypes()
    {
        await Store("Set", V.S("settings/theme"), V.S("dark"));
        V.Eq(V.S("dark"), await Store(second, "Get", V.S("settings/theme")));
        V.Eq(V.Null, await Store("Get", V.S("settings/missing")));
        V.Eq(V.S("fallback"), await Store("Get", V.S("settings/missing"), V.S("fallback")));
        MapValue complex = V.M(("list", V.L(V.I(1), V.F(2.5), V.B(true), V.Null)), ("nested", V.M(("a", V.S("b")))), ("span", V.Sec(2)));
        await Store("Set", V.S("data/complex"), complex);
        MapValue loaded = (MapValue)await Store(second, "Get", V.S("data/complex"));
        V.Eq(V.L(V.I(1), V.F(2.5), V.B(true), V.Null), loaded.Get("list"));
        V.Eq(V.M(("a", V.S("b"))), loaded.Get("nested"));
        V.Eq(V.I(2000), loaded.Get("span"));
        await Store("Set", V.S("data/null"), V.Null);
        V.Eq(V.B(true), await Store("Exists", V.S("data/null")));
        V.Eq(V.B(false), await Store("Exists", V.S("data/none")));
        await Store("Set", V.S("data/mode"), BuiltinEnumerations.Find("Platform")!.Member("Linux"));
        V.Eq(V.S("Linux"), await Store("Get", V.S("data/mode")));
        await V.ThrowsTask("TypeError", async () => await Store("Set", V.S("data/bad"), V.Fn(_ => V.Null)));
    }

    [Fact]
    public async Task RemoveReturnsWhetherTheKeyExisted()
    {
        await Store("Set", V.S("a/b"), V.I(1));
        V.Eq(V.B(true), await Store(second, "Remove", V.S("a/b")));
        V.Eq(V.B(false), await Store("Remove", V.S("a/b")));
        V.Eq(V.Null, await Store("Get", V.S("a/b")));
    }

    [Fact]
    public async Task KeysAreSortedAndFilteredByPrefix()
    {
        foreach (string key in new[] { "contacts/7f", "contacts/2a", "settings/theme", "settings/font", "contactsX" })
        {
            await Store("Set", V.S(key), V.I(1));
        }

        V.Eq(V.Strings("contacts/2a", "contacts/7f", "contactsX", "settings/font", "settings/theme"), await Store("Keys"));
        V.Eq(V.Strings("contacts/2a", "contacts/7f", "contactsX"), await Store("Keys", V.S("contacts")));
        V.Eq(V.Strings("contacts/2a", "contacts/7f"), await Store("Keys", V.S("contacts/")));
        V.Eq(V.Strings(), await Store("Keys", V.S("nothing")));
        await V.ThrowsTask("ValueError", async () => await Store("Keys", V.S("../x")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a//b")]
    [InlineData("/a")]
    [InlineData("a/")]
    [InlineData("a/../b")]
    [InlineData("..")]
    [InlineData("a/b$")]
    [InlineData("café")]
    public async Task InvalidKeysAreRefused(string key)
    {
        await V.ThrowsTask("ValueError", async () => await Store("Set", V.S(key), V.I(1)));
        await V.ThrowsTask("ValueError", async () => await Store("Get", V.S(key)));
    }

    [Fact]
    public async Task KeyAndValueSizeLimitsApply()
    {
        string maximum = new('k', 256);
        await Store("Set", V.S(maximum), V.I(1));
        await V.ThrowsTask("ValueError", async () => await Store("Set", V.S(maximum + "k"), V.I(1)));
        await Store("Set", V.S("big/ok"), V.S(new string('x', 1024 * 1024 - 2)));
        ScriptException exception = await V.ThrowsTask("ValueError", async () => await Store("Set", V.S("big/no"), V.S(new string('x', 1024 * 1024))));
        Assert.Contains("1048576", exception.Message);
        V.Eq(V.Null, await Store("Get", V.S("big/no")));
    }

    [Fact]
    public async Task TheStoreFileIsWriteAheadAndPrivateAndPerRuntime()
    {
        await Store("Set", V.S("a"), V.I(1));
        string file = fixture.Folder.Combine("home", ".local", "share", "ctrl", "store", "default.db");
        Assert.True(File.Exists(file));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(Path.GetDirectoryName(file)!));
        foreach (string sidecar in new[] { file + "-wal", file + "-shm" }.Where(File.Exists))
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(sidecar));
        }
        await using (SqliteConnection raw = new($"Data Source={file};Pooling=False"))
        {
            await raw.OpenAsync();
            await using SqliteCommand command = raw.CreateCommand();
            command.CommandText = "PRAGMA journal_mode";
            Assert.Equal("wal", (string?)await command.ExecuteScalarAsync());
        }

        using HostFixture agent = new("agent");
        IInstanceContext other = agent.Context();
        await agent.Call(other, "DataStore", "Set", V.S("a"), V.I(99));
        V.Eq(V.I(1), await Store("Get", V.S("a")));
        Assert.True(File.Exists(agent.Folder.Combine("home", ".local", "share", "ctrl", "store", "agent.db")));
    }

    [Fact]
    public async Task DataSurvivesARestartOfTheEngine()
    {
        await Store("Set", V.S("persist/me"), V.M(("n", V.I(7))));
        StorePaths paths = new(fixture.Folders, "default");
        await using SqliteDataStore reopened = new(paths, new StoreChangeFeed());
        StoreEntry entry = (await reopened.Get("persist/me"))!;
        Assert.Equal("{\"n\":7}", entry.Json);
    }

    [Fact]
    public async Task WatchDeliversChangesMadeByOtherScriptsWithTheWriterName()
    {
        StreamHandle watch = (StreamHandle)await Store(second, "Watch", V.S("settings/"));
        await Store(first, "Set", V.S("settings/theme"), V.S("dark"));
        await Store(first, "Set", V.S("other/key"), V.S("ignored"));
        await Store(first, "Set", V.S("settings/font"), V.I(14));
        await Store(first, "Remove", V.S("settings/theme"));
        StoreChangeRecord set = await Next(watch);
        Assert.Equal(("settings/theme", "Set", "one"), (set.Key, set.Kind, set.Writer));
        V.Eq(V.S("dark"), set.Value);
        StoreChangeRecord font = await Next(watch);
        Assert.Equal("settings/font", font.Key);
        V.Eq(V.I(14), font.Value);
        StoreChangeRecord removed = await Next(watch);
        Assert.Equal(("settings/theme", "Removed", "one"), (removed.Key, removed.Kind, removed.Writer));
        V.Eq(V.Null, removed.Value);
        await watch.Close();
        await Store(first, "Set", V.S("settings/after"), V.I(1));
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        Assert.Null(await watch.Next(timeout.Token));
    }

    [Fact]
    public async Task EveryWatcherSeesEveryChangeIncludingItsOwn()
    {
        StreamHandle one = (StreamHandle)await Store(first, "Watch");
        StreamHandle two = (StreamHandle)await Store(second, "Watch");
        await Store(first, "Set", V.S("k"), V.I(1));
        await Store(second, "Set", V.S("k"), V.I(2));
        foreach (StreamHandle stream in new[] { one, two })
        {
            Assert.Equal("one", (await Next(stream)).Writer);
            Assert.Equal("two", (await Next(stream)).Writer);
        }
    }

    [Fact]
    public async Task UpdateIsAnAtomicReadModifyWrite()
    {
        V.Eq(V.I(1), await Store("Update", V.S("counter"), V.FnTask((arguments, _) => ValueTask.FromResult(Increment(arguments))), V.I(0)));
        V.Eq(V.I(2), await Store(second, "Update", V.S("counter"), V.FnTask((arguments, _) => ValueTask.FromResult(Increment(arguments))), V.I(0)));
        V.Eq(V.I(2), await Store("Get", V.S("counter")));
        V.Eq(V.I(101), await Store("Update", V.S("fresh"), V.FnTask((arguments, _) => ValueTask.FromResult(Increment(arguments))), V.I(100)));
    }

    [Fact]
    public async Task UpdateRetriesWhenAnotherScriptWritesInTheMeantime()
    {
        await Store("Set", V.S("racy"), V.I(10));
        int calls = 0;
        ScriptValue result = await Store("Update", V.S("racy"), V.FnTask(async (arguments, _) =>
        {
            calls++;
            if (calls == 1)
            {
                await Store(second, "Set", V.S("racy"), V.I(50));
            }

            return Increment(arguments);
        }));
        Assert.Equal(2, calls);
        V.Eq(V.I(51), result);
        V.Eq(V.I(51), await Store("Get", V.S("racy")));
    }

    [Fact]
    public async Task EightConcurrentWritersIncrementExactly()
    {
        int writers = 8;
        int each = 60;
        IInstanceContext[] contexts = [.. Enumerable.Range(0, writers).Select(index => fixture.Context(name: $"w{index}", application: "Alpha"))];
        await Task.WhenAll(contexts.Select(context => Task.Run(async () =>
        {
            for (int step = 0; step < each; step++)
            {
                await Store(context, "Update", V.S("shared/counter"), V.FnTask((arguments, _) => ValueTask.FromResult(Increment(arguments))), V.I(0));
            }
        })));
        V.Eq(V.I(writers * each), await Store("Get", V.S("shared/counter")));
    }

    [Fact]
    public async Task TwoEnginesOnTheSameFileKeepTheCountExact()
    {
        StorePaths paths = new(fixture.Folders, "default");
        StoreChangeFeed otherFeed = new();
        await using SqliteDataStore otherEngine = new(paths, otherFeed);
        StoreAccess other = new(otherEngine, otherFeed, new JsonFormat(), new StoreKeys());
        StoreAccess main = fixture.Services.StoreAccess is StoreAccess existing ? existing : throw new InvalidOperationException();
        IStoreAccess[] accesses = [main, other, main, other, main, other, main, other];
        await Task.WhenAll(accesses.Select((access, index) => Task.Run(async () =>
        {
            for (int step = 0; step < 40; step++)
            {
                await access.Update("two/engines", async current => await ValueTask.FromResult(Increment([current])), V.I(0), $"w{index}");
            }
        })));
        Assert.Equal(320, ((IntegerValue)(await main.Get("two/engines"))!).Value);
    }

    [Fact]
    public async Task TransactionsApplyAllWritesOrNone()
    {
        await Store("Set", V.S("acct/a"), V.I(100));
        await Store("Set", V.S("acct/b"), V.I(0));
        StreamHandle watch = (StreamHandle)await Store(second, "Watch", V.S("acct/"));
        await Store("Transaction", V.FnTask(async (_, _) =>
        {
            ScriptValue a = await Store("Get", V.S("acct/a"));
            await Store("Set", V.S("acct/a"), V.I(((IntegerValue)a).Value - 30));
            await Store("Set", V.S("acct/b"), V.I(30));
            V.Eq(V.I(70), await Store("Get", V.S("acct/a")));
            Assert.Equal(["acct/a", "acct/b"], ((ListValue)await Store("Keys", V.S("acct/"))).Items.Select(item => item.ToText()));
            return V.Null;
        }));
        V.Eq(V.I(70), await Store(second, "Get", V.S("acct/a")));
        V.Eq(V.I(30), await Store(second, "Get", V.S("acct/b")));
        Assert.Equal("acct/a", (await Next(watch)).Key);
        Assert.Equal("acct/b", (await Next(watch)).Key);

        await V.ThrowsTask("UserError", async () => await Store("Transaction", V.FnTask(async (_, _) =>
        {
            await Store("Set", V.S("acct/a"), V.I(0));
            await Store("Remove", V.S("acct/b"));
            throw ScriptException.UserError("abort");
        })));
        V.Eq(V.I(70), await Store("Get", V.S("acct/a")));
        V.Eq(V.I(30), await Store("Get", V.S("acct/b")));
    }

    [Fact]
    public async Task TransactionsRunAgainWhenAReadKeyChanged()
    {
        await Store("Set", V.S("t/source"), V.I(1));
        int runs = 0;
        await Store("Transaction", V.FnTask(async (_, _) =>
        {
            runs++;
            ScriptValue source = await Store("Get", V.S("t/source"));
            if (runs == 1)
            {
                await OutsideTheFlow(async () => await Store(second, "Set", V.S("t/source"), V.I(5)));
            }

            await Store("Set", V.S("t/copy"), source);
            return V.Null;
        }));
        Assert.Equal(2, runs);
        V.Eq(V.I(5), await Store("Get", V.S("t/copy")));
    }

    [Fact]
    public async Task NestedTransactionsJoinTheOuterOne()
    {
        await V.ThrowsTask("UserError", async () => await Store("Transaction", V.FnTask(async (_, _) =>
        {
            await Store("Transaction", V.FnTask(async (_, _) =>
            {
                await Store("Set", V.S("nest/inner"), V.I(1));
                return V.Null;
            }));
            throw ScriptException.UserError("outer fails");
        })));
        V.Eq(V.Null, await Store("Get", V.S("nest/inner")));
    }

    [Fact]
    public async Task CollectionsKeepValuesUnderAGeneratedKeyInTheOrderAdded()
    {
        ScriptValue contacts = await Store("Collection", V.S("contacts"));
        Assert.Equal("StoreCollection", contacts.TypeName);
        string[] keys = new string[3];
        for (int index = 0; index < 3; index++)
        {
            keys[index] = (await fixture.Method(first, contacts, "Add", V.M(("name", V.S($"person{index}"))))).ToText();
            Assert.True(Guid.TryParse(keys[index], out _));
        }

        V.Eq(V.M(("name", V.S("person1"))), await fixture.Method(second, contacts, "Get", V.S(keys[1])));
        V.Eq(V.Strings([.. keys.Select(key => "contacts/" + key).Order(StringComparer.Ordinal)]), await Store("Keys", V.S("contacts/")));
        await fixture.Method(first, contacts, "Set", V.S(keys[1]), V.M(("name", V.S("renamed"))));
        V.Eq(V.B(true), await fixture.Method(first, contacts, "Remove", V.S(keys[0])));
        V.Eq(V.B(false), await fixture.Method(first, contacts, "Remove", V.S(keys[0])));
        string added = (await fixture.Method(first, contacts, "Add", V.M(("name", V.S("last"))))).ToText();
        ListValue all = (ListValue)await fixture.Method(first, contacts, "All");
        Assert.Equal([keys[1], keys[2], added], all.Items.Select(pair => ((ListValue)pair).Items[0].ToText()));
        V.Eq(V.M(("name", V.S("renamed"))), ((ListValue)all.Items[0]).Items[1]);
        V.Eq(V.I(3), await fixture.Method(first, contacts, "Count"));
        ListValue found = (ListValue)await fixture.Method(first, contacts, "Find", V.Fn(arguments => V.B(((MapValue)arguments[0]).Get("name").ToText() == "last")));
        V.Eq(V.S(added), found.Items[0]);
        V.Eq(V.Null, await fixture.Method(first, contacts, "Find", V.Fn(_ => V.B(false))));
        V.Eq(V.Null, await fixture.Method(first, contacts, "Get", V.S("nothing")));
    }

    [Fact]
    public async Task CollectionWatchReportsAddsAndRemovals()
    {
        ScriptValue notes = await Store("Collection", V.S("notes"));
        StreamHandle watch = (StreamHandle)await fixture.Method(second, notes, "Watch");
        string key = (await fixture.Method(first, notes, "Add", V.S("hello"))).ToText();
        await fixture.Method(first, notes, "Remove", V.S(key));
        StoreChangeRecord add = await Next(watch);
        Assert.Equal(("notes/" + key, "Set"), (add.Key, add.Kind));
        Assert.Equal("Removed", (await Next(watch)).Kind);
    }

    [Fact]
    public async Task PermissionsGateEveryFunction()
    {
        IInstanceContext reader = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadStore" } }, "reader");
        IInstanceContext writer = fixture.Context(new PermissionGrant { Permissions = new HashSet<string> { "WriteStore" } }, "writer");
        await Store("Set", V.S("p/key"), V.I(1));
        V.Eq(V.I(1), await Store(reader, "Get", V.S("p/key")));
        await Store(reader, "Keys");
        await Store(reader, "Watch");
        foreach ((string name, ScriptValue[] arguments) in new (string, ScriptValue[])[] { ("Set", [V.S("p/key"), V.I(2)]), ("Remove", [V.S("p/key")]), ("Update", [V.S("p/key"), V.Fn(args => args[0])]), ("Transaction", [V.Fn(_ => V.Null)]) })
        {
            ScriptException exception = await V.ThrowsTask("PermissionError", async () => await Store(reader, name, arguments));
            Assert.Contains("WriteStore", exception.Message);
        }

        await Store(writer, "Set", V.S("p/other"), V.I(3));
        foreach (string name in new[] { "Get", "Exists" })
        {
            ScriptException exception = await V.ThrowsTask("PermissionError", async () => await Store(writer, name, V.S("p/key")));
            Assert.Contains("ReadStore", exception.Message);
        }

        await V.ThrowsTask("PermissionError", async () => await Store(writer, "Keys"));
        await V.ThrowsTask("PermissionError", async () => await Store(writer, "Watch"));
        V.Eq(V.I(1), await Store("Get", V.S("p/key")));
    }

    [Fact]
    public async Task StorePathsLimitKeysAndKeepPrivateAreasPrivate()
    {
        await Store("Set", V.S("ui/theme"), V.S("dark"));
        await Store("Set", V.S("secrets/key"), V.S("hidden"));
        await fixture.Services.StoreAccess.Set("app/Gamma/storage/x", V.S("gamma data"), "seed");
        IInstanceContext scoped = fixture.Context(new PermissionGrant { StorePaths = ["ui", "shared/"], ApplicationName = "Beta" }, "scoped");
        V.Eq(V.S("dark"), await Store(scoped, "Get", V.S("ui/theme")));
        await V.ThrowsTask("PermissionError", async () => await Store(scoped, "Get", V.S("secrets/key")));
        await V.ThrowsTask("PermissionError", async () => await Store(scoped, "Set", V.S("secrets/key"), V.I(1)));
        await V.ThrowsTask("PermissionError", async () => await Store(scoped, "Keys", V.S("secrets/")));
        V.Eq(V.Strings("ui/theme"), await Store(scoped, "Keys"));
        await Store(scoped, "Set", V.S("shared/note"), V.I(1));
        await V.ThrowsTask("PermissionError", async () => await Store(scoped, "Get", V.S("uiX/theme")));

        IInstanceContext open = fixture.Context(new PermissionGrant { ApplicationName = "Beta" }, "open");
        await V.ThrowsTask("PermissionError", async () => await Store(open, "Get", V.S("app/Gamma/storage/x")));
        await V.ThrowsTask("PermissionError", async () => await Store(open, "Set", V.S("app/Gamma/storage/x"), V.I(1)));
        Assert.DoesNotContain("app/Gamma/storage/x", ((ListValue)await Store(open, "Keys")).Items.Select(item => item.ToText()));
        Assert.DoesNotContain("app/Gamma/storage/x", ((ListValue)await Store(open, "Keys", V.S("app/"))).Items.Select(item => item.ToText()));

        IInstanceContext named = fixture.Context(new PermissionGrant { StorePaths = ["app/Gamma"], ApplicationName = "Beta" }, "named");
        V.Eq(V.S("gamma data"), await Store(named, "Get", V.S("app/Gamma/storage/x")));
        await V.ThrowsTask("PermissionError", async () => await Store(named, "Get", V.S("app/Delta/storage/x")));

        StreamHandle watch = (StreamHandle)await Store(scoped, "Watch");
        await Store("Set", V.S("secrets/other"), V.I(1));
        await Store("Set", V.S("ui/font"), V.I(2));
        Assert.Equal("ui/font", (await Next(watch)).Key);
    }

    [Fact]
    public async Task StorageIsPrivatePerApplicationAndNeedsNoPermission()
    {
        IInstanceContext none = fixture.Context(new PermissionGrant { Permissions = new HashSet<string>(), ApplicationName = "Alpha" }, "none");
        IInstanceContext other = fixture.Context(new PermissionGrant { Permissions = new HashSet<string>(), ApplicationName = "Beta" }, "other");
        await fixture.Call(none, "Storage", "Set", V.S("volume"), V.I(7));
        await fixture.Call(none, "Storage", "Set", V.S("nested/path"), V.M(("a", V.L(V.I(1)))));
        V.Eq(V.I(7), await fixture.Call(none, "Storage", "Get", V.S("volume")));
        V.Eq(V.I(0), await fixture.Call(none, "Storage", "Get", V.S("missing"), V.I(0)));
        V.Eq(V.Null, await fixture.Call(other, "Storage", "Get", V.S("volume")));
        V.Eq(V.Strings("nested/path", "volume"), await fixture.Call(none, "Storage", "Keys"));
        V.Eq(V.Strings(), await fixture.Call(other, "Storage", "Keys"));
        V.Eq(V.B(true), await fixture.Call(none, "Storage", "Remove", V.S("volume")));
        V.Eq(V.B(false), await fixture.Call(none, "Storage", "Remove", V.S("volume")));
        await V.ThrowsTask("ValueError", async () => await fixture.Call(none, "Storage", "Set", V.S("bad key"), V.I(1)));
        V.Eq(V.M(("a", V.L(V.I(1)))), await Store(fixture.Context(new PermissionGrant { StorePaths = ["app/Alpha"], ApplicationName = "Gamma" }, "peek"), "Get", V.S("app/Alpha/storage/nested/path")));
        IInstanceContext nameless = fixture.Context(new PermissionGrant { ApplicationName = "" }, "nameless", application: "");
        Assert.Throws<ScriptException>(() => fixture.Call(nameless, "Storage", "Keys").GetAwaiter().GetResult());
    }

    [Fact]
    public async Task StorageDirectoriesAreCreatedPrivateUnderTheXdgFolders()
    {
        string data = ((StringValue)await fixture.Call(first, "Storage", "DataDirectory")).Text;
        string cache = ((StringValue)await fixture.Call(first, "Storage", "CacheDirectory")).Text;
        string configuration = ((StringValue)await fixture.Call(first, "Storage", "ConfigurationDirectory")).Text;
        Assert.Equal(fixture.Folder.Combine("home", ".local", "share", "Alpha"), data);
        Assert.Equal(fixture.Folder.Combine("home", ".cache", "Alpha"), cache);
        Assert.Equal(fixture.Folder.Combine("home", ".config", "Alpha"), configuration);
        foreach (string folder in new[] { data, cache, configuration })
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
        }

        Assert.Equal(data, ((StringValue)await fixture.Call(first, "Storage", "DataDirectory")).Text);
        IInstanceContext reserved = fixture.Context(application: "ctrl");
        await V.ThrowsTask("ValueError", async () => await fixture.Call(reserved, "Storage", "ConfigurationDirectory"));
    }

    private async Task<ScriptValue?> Stored(string key)
        => await fixture.Services.StoreAccess.Get(key);

    [Fact]
    public async Task PersistedStatesAreBatchedLoadedBackAndFlushedWhenTheInstanceStops()
    {
        IPersistentStateStore states = fixture.Services.StateStores.Create(first);
        StateKey volume = new() { Kind = StateStorageKind.Persisted, Key = "volume" };
        Assert.Null(await states.Load(volume));
        using IStoreListener watch = fixture.Services.Feed.Listen("app/Alpha/");
        for (int step = 1; step <= 5; step++)
        {
            await states.Save(volume, V.I(step * 10));
        }

        V.Eq(V.I(50), (await states.Load(volume))!);
        Assert.Null(await Stored("app/Alpha/state/volume"));
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(10));
        StoreChangeEvent written = (await watch.Next(limit.Token))!;
        Assert.Equal("app/Alpha/state/volume", written.Key);
        Assert.Equal("50", written.Json);
        V.Eq(V.I(50), (await Stored("app/Alpha/state/volume"))!);
        using CancellationTokenSource quiet = new(TimeSpan.FromMilliseconds(900));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => await watch.Next(quiet.Token));

        await states.Save(volume, V.I(7));
        await first.Stop();
        V.Eq(V.I(7), (await Stored("app/Alpha/state/volume"))!);
        await V.ThrowsTask("CancelledError", async () => await states.Save(volume, V.I(8)));
    }

    [Fact]
    public async Task LoadFallsBackToTheFormerName()
    {
        IPersistentStateStore states = fixture.Services.StateStores.Create(first);
        await fixture.Services.StoreAccess.Set("app/Alpha/state/oldName", V.S("kept"), "seed");
        StateKey renamed = new() { Kind = StateStorageKind.Persisted, Key = "newName", FormerKey = "oldName" };
        V.Eq(V.S("kept"), (await states.Load(renamed))!);
        await fixture.Services.StoreAccess.Set("app/Alpha/state/newName", V.S("current"), "seed");
        V.Eq(V.S("current"), (await states.Load(renamed))!);
        Assert.Null(await states.Load(new StateKey { Kind = StateStorageKind.Persisted, Key = "none", FormerKey = "alsoNone" }));
    }

    [Fact]
    public async Task RejectedValuesAreKeptWithTheirReasonAndCanBeListedAndReset()
    {
        IPersistentStateStore states = fixture.Services.StateStores.Create(first);
        StateKey volume = new() { Kind = StateStorageKind.Persisted, Key = "volume" };
        await states.Reject(volume, V.S("loud"), "Expected Integer but got String");
        IReadOnlyDictionary<string, ScriptValue> rejected = await states.Rejected("Alpha");
        MapValue entry = (MapValue)rejected["volume"];
        V.Eq(V.S("loud"), entry.Get("Value"));
        V.Eq(V.S("Expected Integer but got String"), entry.Get("Reason"));
        Assert.True(((IntegerValue)entry.Get("Time")).Value > 1_600_000_000_000);
        Assert.Null(await states.Load(volume));
        await states.Save(volume, V.I(1));
        await states.DisposeAsync();
        await states.Reset("Alpha", "volume");
        Assert.Empty(await states.Rejected("Alpha"));
        Assert.Null(await Stored("app/Alpha/state/volume"));
        await V.ThrowsTask("ValueError", async () => await states.Reset("Alpha", "bad name"));
        await V.ThrowsTask("ValueError", async () => await fixture.Services.StateStores.Create(first).Save(volume with { Key = "bad name" }, V.I(1)));
        await V.ThrowsTask("UnsupportedError", async () => await states.Load(volume with { Kind = StateStorageKind.Secret }));
    }

    [Fact]
    public async Task SharedStatesAreWrittenAtOnceFollowTheStoreAndCheckPermissions()
    {
        IPersistentStateStore one = fixture.Services.StateStores.Create(first);
        IPersistentStateStore two = fixture.Services.StateStores.Create(second);
        StateKey theme = new() { Kind = StateStorageKind.Shared, Key = "ui/theme" };
        List<ScriptValue> seen = [];
        using IDisposable subscription = two.Watch(theme, seen.Add);
        await one.Save(theme, V.S("Dark"));
        V.Eq(V.S("Dark"), (await Stored("ui/theme"))!);
        await Store(first, "Set", V.S("ui/other"), V.I(1));
        await Store(first, "Remove", V.S("ui/theme"));
        Assert.Single(seen);
        V.Eq(V.S("Dark"), seen[0]);
        subscription.Dispose();
        await one.Save(theme, V.S("Light"));
        Assert.Single(seen);
        V.Eq(V.S("Light"), (await two.Load(theme))!);

        IPersistentStateStore denied = fixture.Services.StateStores.Create(fixture.Context(new PermissionGrant { Permissions = new HashSet<string>(), ApplicationName = "Alpha" }, "denied"));
        await V.ThrowsTask("PermissionError", async () => await denied.Load(theme));
        await V.ThrowsTask("PermissionError", async () => await denied.Save(theme, V.S("x")));
        StateKey own = new() { Kind = StateStorageKind.Persisted, Key = "free" };
        await denied.Save(own, V.I(1));
        V.Eq(V.I(1), (await denied.Load(own))!);
    }

    [Fact]
    public async Task ApplicationNamesBelongToOneFileUnlessBothShare()
    {
        IApplicationClaims claims = fixture.Services.Claims;
        await claims.Claim("Notes", "/scripts/Notes.ctrl", false);
        await claims.Claim("Notes", "/scripts/Notes.ctrl", false);
        ScriptException exception = await V.ThrowsTask("UserError", async () => await claims.Claim("Notes", "/other/Notes.ctrl", false));
        Assert.Contains("/scripts/Notes.ctrl", exception.Message);
        await V.ThrowsTask("UserError", async () => await claims.Claim("Notes", "/other/Notes.ctrl", true));
        await claims.Claim("Shared", "/a.ctrl", true);
        await claims.Claim("Shared", "/b.ctrl", true);
        await V.ThrowsTask("UserError", async () => await claims.Claim("Shared", "/c.ctrl", false));
        await V.ThrowsTask("ValueError", async () => await claims.Claim("bad name", "/a.ctrl", false));
    }
}
