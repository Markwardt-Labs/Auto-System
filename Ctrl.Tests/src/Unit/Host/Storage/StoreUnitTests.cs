namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class StoreUnitTests
{
    private readonly StoreKeys keys = new();

    private sealed class FakeStore : IDataStore
    {
        private long version;

        public Dictionary<string, StoreEntry> Entries { get; } = [];

        public List<StoreCommit> Commits { get; } = [];

        public int ConflictsToInject { get; set; }

        public ValueTask<StoreEntry?> Get(string key, CancellationToken cancellation = default)
            => ValueTask.FromResult(Entries.GetValueOrDefault(key));

        public ValueTask<IReadOnlyList<StoreEntry>> List(string prefix, bool insertionOrder = false, CancellationToken cancellation = default)
            => ValueTask.FromResult<IReadOnlyList<StoreEntry>>([.. Entries.Values.Where(entry => entry.Key.StartsWith(prefix, StringComparison.Ordinal))]);

        public ValueTask<StoreCommitResult> Commit(StoreCommit commit, string writer, CancellationToken cancellation = default)
        {
            Commits.Add(commit);
            if (ConflictsToInject > 0)
            {
                ConflictsToInject--;
                return ValueTask.FromResult(new StoreCommitResult(false, []));
            }

            List<StoreChangeEvent> changes = [];
            foreach (StoreWrite write in commit.Writes)
            {
                if (write.Json is null)
                {
                    if (Entries.Remove(write.Key))
                    {
                        changes.Add(new StoreChangeEvent { Key = write.Key, Kind = "Removed", Writer = writer });
                    }
                }
                else
                {
                    Entries[write.Key] = new StoreEntry { Key = write.Key, Json = write.Json, Version = ++version };
                    changes.Add(new StoreChangeEvent { Key = write.Key, Kind = "Set", Json = write.Json, Writer = writer });
                }
            }

            return ValueTask.FromResult(new StoreCommitResult(true, changes));
        }

        public ValueTask DisposeAsync()
            => ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("settings/theme", true)]
    [InlineData("a", true)]
    [InlineData("a.b_c-d/e1", true)]
    [InlineData("..hidden/x", true)]
    [InlineData("a/..b", true)]
    [InlineData("", false)]
    [InlineData("a/", false)]
    [InlineData("/a", false)]
    [InlineData("a//b", false)]
    [InlineData("a/../b", false)]
    [InlineData("..", false)]
    [InlineData("a b", false)]
    [InlineData("a:b", false)]
    [InlineData("a\\b", false)]
    [InlineData("café", false)]
    public void KeyRules(string key, bool valid)
    {
        if (valid)
        {
            keys.ValidateKey(key);
        }
        else
        {
            V.Throws("ValueError", () => keys.ValidateKey(key));
        }
    }

    [Fact]
    public void KeysAreAtMost256Characters()
    {
        keys.ValidateKey(new string('a', 256));
        V.Throws("ValueError", () => keys.ValidateKey(new string('a', 257)));
        V.Throws("ValueError", () => keys.ValidatePrefix(new string('a', 257)));
        Assert.Equal(256, keys.MaximumLength);
        Assert.Equal(1024 * 1024, keys.MaximumValueBytes);
    }

    [Theory]
    [InlineData("", true)]
    [InlineData("a/", true)]
    [InlineData("a/b/", true)]
    [InlineData("par", true)]
    [InlineData("a/../", false)]
    [InlineData("a b", false)]
    public void PrefixRules(string prefix, bool valid)
    {
        if (valid)
        {
            keys.ValidatePrefix(prefix);
        }
        else
        {
            V.Throws("ValueError", () => keys.ValidatePrefix(prefix));
        }
    }

    [Theory]
    [InlineData("name", true)]
    [InlineData("a.b-c_d", true)]
    [InlineData("a/b", false)]
    [InlineData("", false)]
    [InlineData("..", false)]
    public void SegmentRules(string segment, bool valid)
        => Assert.Equal(valid, keys.IsSegment(segment));

    [Fact]
    public void TheFeedDeliversInOrderToMatchingSubscribersUntilTheyUnsubscribe()
    {
        StoreChangeFeed feed = new();
        List<string> all = [];
        List<string> settings = [];
        using IDisposable everything = feed.Subscribe(string.Empty, change => all.Add(change.Key));
        IDisposable scoped = feed.Subscribe("settings/", change => settings.Add(change.Key));
        feed.Subscribe("boom", _ => throw new InvalidOperationException("bad handler"));
        feed.Publish([new StoreChangeEvent { Key = "settings/a", Kind = "Set", Writer = "w" }, new StoreChangeEvent { Key = "other", Kind = "Set", Writer = "w" }, new StoreChangeEvent { Key = "boom/x", Kind = "Set", Writer = "w" }]);
        scoped.Dispose();
        feed.Publish([new StoreChangeEvent { Key = "settings/b", Kind = "Removed", Writer = "w" }]);
        Assert.Equal(["settings/a", "other", "boom/x", "settings/b"], all);
        Assert.Equal(["settings/a"], settings);
    }

    [Fact]
    public async Task ListenersQueueChangesApplyTheFilterAndEndWhenDisposed()
    {
        StoreChangeFeed feed = new();
        IStoreListener listener = feed.Listen("a/", key => !key.EndsWith("/hidden", StringComparison.Ordinal));
        feed.Publish([new StoreChangeEvent { Key = "a/1", Kind = "Set", Writer = "w" }, new StoreChangeEvent { Key = "a/hidden", Kind = "Set", Writer = "w" }, new StoreChangeEvent { Key = "b/1", Kind = "Set", Writer = "w" }, new StoreChangeEvent { Key = "a/2", Kind = "Set", Writer = "w" }]);
        Assert.Equal("a/1", (await listener.Next())!.Key);
        Assert.Equal("a/2", (await listener.Next())!.Key);
        Task<StoreChangeEvent?> waiting = listener.Next().AsTask();
        Assert.False(waiting.IsCompleted);
        listener.Dispose();
        Assert.Null(await waiting);
        feed.Publish([new StoreChangeEvent { Key = "a/3", Kind = "Set", Writer = "w" }]);
        Assert.Null(await listener.Next());
    }

    [Fact]
    public async Task AccessConvertsValuesToJsonAndEnforcesSizeAndKeyRules()
    {
        FakeStore store = new();
        StoreAccess access = new(store, new StoreChangeFeed(), new JsonFormat(), keys);
        await access.Set("a/b", V.M(("n", V.I(1)), ("s", V.Sec(1))), "w");
        Assert.Equal("{\"n\":1,\"s\":1000}", store.Entries["a/b"].Json);
        V.Eq(V.M(("n", V.I(1)), ("s", V.I(1000))), (await access.Get("a/b"))!);
        Assert.Null(await access.Get("a/none"));
        await V.ThrowsTask("ValueError", async () => await access.Set("bad key", V.I(1), "w"));
        await V.ThrowsTask("ValueError", async () => await access.Set("big", V.S(new string('x', 1024 * 1024)), "w"));
        await V.ThrowsTask("TypeError", async () => await access.Set("fn", V.Fn(_ => V.Null), "w"));
        Assert.Single(store.Entries);
        V.Eq(V.B(true), V.B(await access.Remove("a/b", "w")));
        V.Eq(V.B(false), V.B(await access.Remove("a/b", "w")));
    }

    [Fact]
    public async Task UpdateRetriesOnConflictWithTheLatestValue()
    {
        FakeStore store = new() { ConflictsToInject = 3 };
        store.Entries["n"] = new StoreEntry { Key = "n", Json = "1", Version = 1 };
        StoreAccess access = new(store, new StoreChangeFeed(), new JsonFormat(), keys);
        int calls = 0;
        ScriptValue result = await access.Update("n", current =>
        {
            calls++;
            return ValueTask.FromResult<ScriptValue>(V.I(((IntegerValue)current).Value + 1));
        }, V.I(0), "w");
        Assert.Equal(4, calls);
        V.Eq(V.I(2), result);
        Assert.All(store.Commits, commit => Assert.Equal(new StoreRead("n", 1), commit.Reads.Single()));
    }

    [Fact]
    public async Task UpdateGivesUpWhenTheKeyNeverSettles()
    {
        FakeStore store = new() { ConflictsToInject = int.MaxValue };
        StoreAccess access = new(store, new StoreChangeFeed(), new JsonFormat(), keys);
        ScriptException exception = await V.ThrowsTask("DatabaseError", async () => await access.Update("n", current => ValueTask.FromResult(current), V.I(0), "w"));
        Assert.Contains("keep changing", exception.Message);
    }

    [Fact]
    public async Task TransactionsBufferWritesAndCommitOnceWithTheReadSet()
    {
        FakeStore store = new();
        store.Entries["a"] = new StoreEntry { Key = "a", Json = "10", Version = 5 };
        StoreAccess access = new(store, new StoreChangeFeed(), new JsonFormat(), keys);
        ScriptValue result = await access.Transaction(async () =>
        {
            ScriptValue a = (await access.Get("a"))!;
            await access.Set("b", a, "w");
            await access.Remove("a", "w");
            Assert.Null(await access.Get("a"));
            V.Eq(V.I(10), (await access.Get("b"))!);
            Assert.Equal(["b"], await access.Keys(string.Empty));
            return V.S("done");
        }, "w");
        V.Eq(V.S("done"), result);
        StoreCommit commit = Assert.Single(store.Commits);
        Assert.Equal([new StoreRead("a", 5)], commit.Reads);
        Assert.Equal([new StoreWrite("b", "10"), new StoreWrite("a", null)], commit.Writes);
        Assert.Equal(["b"], store.Entries.Keys);
    }

    [Fact]
    public async Task ReadOnlyTransactionsCommitNothingAndFailedOnesWriteNothing()
    {
        FakeStore store = new();
        store.Entries["a"] = new StoreEntry { Key = "a", Json = "1", Version = 1 };
        StoreAccess access = new(store, new StoreChangeFeed(), new JsonFormat(), keys);
        await access.Transaction(async () => (await access.Get("a"))!, "w");
        Assert.Empty(store.Commits);
        await V.ThrowsTask("UserError", async () => await access.Transaction(async () =>
        {
            await access.Set("a", V.I(2), "w");
            throw ScriptException.UserError("no");
        }, "w"));
        Assert.Empty(store.Commits);
        V.Eq(V.I(1), (await access.Get("a"))!);
    }

    [Fact]
    public async Task EntriesAndKeysFollowThePrefixAndOverlayTransactionWrites()
    {
        FakeStore store = new();
        store.Entries["c/2"] = new StoreEntry { Key = "c/2", Json = "2", Version = 1 };
        store.Entries["c/1"] = new StoreEntry { Key = "c/1", Json = "1", Version = 2 };
        store.Entries["d/1"] = new StoreEntry { Key = "d/1", Json = "9", Version = 3 };
        StoreAccess access = new(store, new StoreChangeFeed(), new JsonFormat(), keys);
        Assert.Equal(["c/1", "c/2"], await access.Keys("c/"));
        Assert.Equal(2, (await access.Entries("c/")).Count);
        await access.Transaction(async () =>
        {
            await access.Set("c/3", V.I(3), "w");
            await access.Set("c/2", V.I(22), "w");
            await access.Remove("c/1", "w");
            await access.Set("d/2", V.I(0), "w");
            Assert.Equal(["c/2", "c/3"], await access.Keys("c/"));
            Assert.Equal([22L, 3L], (await access.Entries("c/")).Select(pair => ((IntegerValue)pair.Value).Value));
            return V.Null;
        }, "w");
    }

    [Fact]
    public async Task DataStoreLibraryChecksPermissionsBeforeTouchingTheStore()
    {
        UnitHost host = new();
        Mock<IStoreAccess> access = new();
        IBuiltinRegistry registry = host.Registry(new DataStoreLibrary(host.Accessor, access.Object, keys));
        IInstanceContext none = host.Context(new PermissionGrant { Permissions = UnitHost.Set() });
        foreach ((string name, ScriptValue[] arguments) in new (string, ScriptValue[])[]
        {
            ("Get", [V.S("a")]), ("Set", [V.S("a"), V.I(1)]), ("Remove", [V.S("a")]), ("Exists", [V.S("a")]), ("Keys", []), ("Update", [V.S("a"), V.Fn(args => args[0])]), ("Transaction", [V.Fn(_ => V.Null)]), ("Watch", []),
        })
        {
            await V.ThrowsTask("PermissionError", async () => await host.Call(registry, none, "DataStore", name, arguments));
        }

        access.VerifyNoOtherCalls();
        IInstanceContext scoped = host.Context(new PermissionGrant { StorePaths = ["ok"] });
        await V.ThrowsTask("PermissionError", async () => await host.Call(registry, scoped, "DataStore", "Get", V.S("nope/x")));
        access.VerifyNoOtherCalls();
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, host.Context(), "DataStore", "Collection", V.S("bad name")));
        access.Setup(item => item.Get("ok/x", It.IsAny<CancellationToken>())).ReturnsAsync(V.I(1));
        V.Eq(V.I(1), await host.Call(registry, scoped, "DataStore", "Get", V.S("ok/x")));
        access.Setup(item => item.Set("ok/y", It.IsAny<ScriptValue>(), "i1", It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        await host.Call(registry, scoped, "DataStore", "Set", V.S("ok/y"), V.I(2));
        access.Verify(item => item.Set("ok/y", It.IsAny<ScriptValue>(), "i1", It.IsAny<CancellationToken>()));
    }

    [Fact]
    public async Task StorageMapsKeysIntoThePrivateAreaWithoutPermissions()
    {
        UnitHost host = new();
        Mock<IStoreAccess> access = new();
        Mock<IStorePaths> paths = new();
        paths.Setup(item => item.DataDirectory("Notes")).Returns("/data/Notes");
        IBuiltinRegistry registry = host.Registry(new StorageLibrary(host.Accessor, access.Object, keys, paths.Object));
        IInstanceContext context = host.Context(new PermissionGrant { Permissions = UnitHost.Set(), ApplicationName = "Notes" });
        access.Setup(item => item.Get("app/Notes/storage/volume", It.IsAny<CancellationToken>())).ReturnsAsync(V.I(3));
        V.Eq(V.I(3), await host.Call(registry, context, "Storage", "Get", V.S("volume")));
        access.Setup(item => item.Set("app/Notes/storage/a/b", It.IsAny<ScriptValue>(), "i1", It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        await host.Call(registry, context, "Storage", "Set", V.S("a/b"), V.I(1));
        access.Setup(item => item.Keys("app/Notes/storage/", It.IsAny<CancellationToken>())).ReturnsAsync(["app/Notes/storage/a/b", "app/Notes/storage/volume"]);
        V.Eq(V.Strings("a/b", "volume"), await host.Call(registry, context, "Storage", "Keys"));
        V.Eq(V.S("/data/Notes"), await host.Call(registry, context, "Storage", "DataDirectory"));
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, context, "Storage", "Get", V.S("../escape")));
        await V.ThrowsTask("ValueError", async () => await host.Call(registry, host.Context(new PermissionGrant { ApplicationName = "no/slash" }), "Storage", "Keys"));
    }
}
