namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class FileSystemLibraryTests
{
    public FileSystemLibraryTests()
    {
        registry = host.Registry(new FileSystemLibrary(host.Accessor, files.Object));
        context = host.Context();
    }

    private readonly UnitHost host = new();
    private readonly Mock<IFileOperations> files = new();
    private readonly IBuiltinRegistry registry;
    private readonly IInstanceContext context;

    private Task<ScriptValue> Call(IInstanceContext instance, string name, params ScriptValue[] arguments)
        => host.Call(registry, instance, "FileSystem", name, arguments);

    private Task<ScriptValue> Call(string name, params ScriptValue[] arguments)
        => Call(context, name, arguments);

    [Fact]
    public async Task PathsResolveAgainstTheInstanceWorkingDirectoryAndAreNormalized()
    {
        files.Setup(item => item.ReadText("/work/sub/a.txt", It.IsAny<CancellationToken>())).ReturnsAsync("x");
        V.Eq(V.S("x"), await Call("ReadText", V.S("sub/./b/../a.txt")));
        files.Setup(item => item.ReadText("/etc/hosts", It.IsAny<CancellationToken>())).ReturnsAsync("h");
        V.Eq(V.S("h"), await Call("ReadText", V.S("/etc/hosts/")));
    }

    [Fact]
    public async Task ReadLinesSplitsLikeStringLines()
    {
        files.Setup(item => item.ReadText("/work/f", It.IsAny<CancellationToken>())).ReturnsAsync("a\r\nb\n\nc\n");
        V.Eq(V.Strings("a", "b", "", "c"), await Call("ReadLines", V.S("f")));
        files.Setup(item => item.ReadText("/work/e", It.IsAny<CancellationToken>())).ReturnsAsync(string.Empty);
        V.Eq(V.Strings(), await Call("ReadLines", V.S("e")));
    }

    [Fact]
    public async Task WritesPassUtf8BytesAndAcceptTextOrBytes()
    {
        files.Setup(item => item.WriteBytes(It.IsAny<string>(), It.IsAny<ReadOnlyMemory<byte>>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        await Call("WriteText", V.S("a.txt"), V.S("hé"));
        files.Verify(item => item.WriteBytes("/work/a.txt", It.Is<ReadOnlyMemory<byte>>(data => data.ToArray().SequenceEqual(new byte[] { 0x68, 0xC3, 0xA9 })), It.IsAny<CancellationToken>()));
        await Call("WriteBytes", V.S("b.bin"), new BytesValue(new byte[] { 1, 2 }));
        files.Verify(item => item.WriteBytes("/work/b.bin", It.Is<ReadOnlyMemory<byte>>(data => data.ToArray().SequenceEqual(new byte[] { 1, 2 })), It.IsAny<CancellationToken>()));
        await V.ThrowsTask("TypeError", async () => await Call("WriteBytes", V.S("c"), V.I(1)));
    }

    [Fact]
    public async Task EveryOperationChecksItsPermissionFirst()
    {
        IInstanceContext none = host.Context(new PermissionGrant { Permissions = UnitHost.Set() });
        (string Name, ScriptValue[] Arguments, string Permission)[] cases =
        [
            ("ReadText", [V.S("a")], "ReadFiles"), ("ReadLines", [V.S("a")], "ReadFiles"), ("ReadBytes", [V.S("a")], "ReadFiles"), ("Exists", [V.S("a")], "ReadFiles"), ("IsFile", [V.S("a")], "ReadFiles"),
            ("IsDirectory", [V.S("a")], "ReadFiles"), ("ListDirectory", [V.S("a")], "ReadFiles"), ("Glob", [V.S("*")], "ReadFiles"), ("GetInformation", [V.S("a")], "ReadFiles"), ("Watch", [V.S("a")], "ReadFiles"),
            ("WriteText", [V.S("a"), V.S("b")], "WriteFiles"), ("AppendText", [V.S("a"), V.S("b")], "WriteFiles"), ("WriteBytes", [V.S("a"), V.S("b")], "WriteFiles"), ("CreateDirectory", [V.S("a")], "WriteFiles"),
            ("Remove", [V.S("a")], "WriteFiles"), ("MoveToTrash", [V.S("a")], "WriteFiles"), ("Copy", [V.S("a"), V.S("b")], "ReadFiles"), ("Move", [V.S("a"), V.S("b")], "WriteFiles"), ("CreateTemporaryDirectory", [], "WriteFiles"),
        ];
        foreach ((string name, ScriptValue[] arguments, string permission) in cases)
        {
            ScriptException exception = await V.ThrowsTask("PermissionError", async () => await Call(none, name, arguments));
            Assert.Contains(permission, exception.Message);
        }

        files.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task CopyNeedsReadOnTheSourceAndWriteOnTheDestination()
    {
        IInstanceContext readOnly = host.Context(new PermissionGrant { Permissions = UnitHost.Set("ReadFiles") });
        ScriptException exception = await V.ThrowsTask("PermissionError", async () => await Call(readOnly, "Copy", V.S("a"), V.S("b")));
        Assert.Contains("WriteFiles", exception.Message);
        files.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RemovalsAndMovesActOnLinksThemselves()
    {
        host.Paths.Setup(item => item.ResolveSymbolicLinks("/work/link")).Returns("/etc/passwd");
        host.Paths.Setup(item => item.ResolveSymbolicLinks("/work")).Returns("/work");
        IInstanceContext scoped = host.Context(new PermissionGrant { Paths = ["/work"] });
        files.Setup(item => item.Remove(It.IsAny<string>(), It.IsAny<bool>())).Returns(ValueTask.CompletedTask);
        await Call(scoped, "Remove", V.S("link"));
        files.Verify(item => item.Remove("/work/link", false));
        await V.ThrowsTask("PermissionError", async () => await Call(scoped, "ReadText", V.S("link")));
    }

    [Fact]
    public async Task ListDirectoryConvertsEntriesToRecords()
    {
        files.Setup(item => item.List("/work/d", true, It.IsAny<CancellationToken>())).ReturnsAsync([new FileEntry { Name = "a", Path = "/work/d/a", IsFile = true, IsDirectory = false, IsSymbolicLink = false, Size = 3, Modified = 99 }]);
        RecordValue entry = (RecordValue)((ListValue)await Call("ListDirectory", V.S("d"), V.B(true))).Items[0];
        Assert.Equal("DirectoryEntry", entry.Type.Name);
        V.Eq(V.S("/work/d/a"), entry.Get("Path"));
        V.Eq(V.I(3), entry.Get("Size"));
        V.Eq(V.I(99), entry.Get("Modified"));
        files.Setup(item => item.Describe("/work/none")).ReturnsAsync((FileEntry?)null);
        V.Eq(V.Null, await Call("GetInformation", V.S("none")));
    }

    [Fact]
    public async Task GlobDefaultsToTheWorkingDirectoryAndPassesFlags()
    {
        files.Setup(item => item.Glob("**/*.log", "/work", true, It.IsAny<CancellationToken>())).ReturnsAsync(["/work/a.log"]);
        V.Eq(V.Strings("/work/a.log"), await Call("Glob", V.S("**/*.log"), V.Null, V.B(true)));
        files.Setup(item => item.Glob("*.txt", "/other", false, It.IsAny<CancellationToken>())).ReturnsAsync([]);
        V.Eq(V.Strings(), await Call("Glob", V.S("*.txt"), V.S("/other")));
    }

    [Fact]
    public async Task CopyPassesOverwriteAndExcludePatterns()
    {
        files.Setup(item => item.Copy(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<IReadOnlyList<string>>(), It.IsAny<CancellationToken>())).Returns(ValueTask.CompletedTask);
        await Call("Copy", V.S("a"), V.S("b"), V.B(true), V.Strings("*.log", "build/**"));
        files.Verify(item => item.Copy("/work/a", "/work/b", true, It.Is<IReadOnlyList<string>>(list => list.SequenceEqual(new[] { "*.log", "build/**" })), It.IsAny<CancellationToken>()));
        await V.ThrowsTask("TypeError", async () => await Call("Copy", V.S("a"), V.S("b"), V.B(false), V.L(V.I(1))));
    }

    [Fact]
    public async Task TemporaryDirectoriesAreTrackedForRemoval()
    {
        files.Setup(item => item.CreateTemporaryDirectory()).ReturnsAsync("/tmp/ctrl-x");
        V.Eq(V.S("/tmp/ctrl-x"), await Call("CreateTemporaryDirectory"));
        Mock<IResourceScope> resources = new();
        Mock<IChildProcessScope> children = new();
        InstanceContext tracked = new("t", "/work", host.Gate(), new InstanceEnvironment(new EnvironmentFilter(), new Dictionary<string, string>()), children.Object, resources.Object);
        await Call(tracked, "CreateTemporaryDirectory");
        resources.Verify(item => item.Track(It.Is<IAsyncDisposable>(resource => resource is TemporaryDirectory)));
    }

    [Fact]
    public async Task WatchTracksTheWatcherAndTurnsEventsIntoRecords()
    {
        Mock<IFileWatcher> watcher = new();
        Queue<FileChangeEvent?> events = new([new FileChangeEvent { Kind = "Renamed", Path = "/work/new" }, null]);
        watcher.Setup(item => item.Next(It.IsAny<CancellationToken>())).Returns(() => ValueTask.FromResult(events.Dequeue()));
        files.Setup(item => item.Watch("/work/w", true)).Returns(watcher.Object);
        Mock<IResourceScope> resources = new();
        InstanceContext tracked = new("t", "/work", host.Gate(), new InstanceEnvironment(new EnvironmentFilter(), new Dictionary<string, string>()), new ChildProcessScope(), resources.Object);
        StreamHandle stream = (StreamHandle)await Call(tracked, "Watch", V.S("w"), V.B(true));
        resources.Verify(item => item.Track(watcher.Object));
        RecordValue change = (RecordValue)(await stream.Next())!;
        Assert.Equal("Renamed", ((EnumerationMember)change.Get("Kind")).Name);
        V.Eq(V.S("/work/new"), change.Get("Path"));
        Assert.Null(await stream.Next());
        await stream.Close();
        resources.Verify(item => item.Release(watcher.Object));
        watcher.Verify(item => item.DisposeAsync());
    }
}
