#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class CliDaemonRunTests : IAsyncLifetime
{
    private readonly CliHarness cli = new();
    private readonly CancellationTokenSource stop = new();
    private Task<int> daemon = Task.FromResult(0);
    private IRuntimeLocations locations = null!;

    public async Task InitializeAsync()
    {
        string config = Path.Combine(cli.Folders.ConfigurationHome, "ctrl");
        Directory.CreateDirectory(config);
        File.SetUnixFileMode(cli.Work, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(config, "config.json"), JsonSerializer.Serialize(new { trustedDirs = new[] { new { path = cli.Work, maximumPermissions = new[] { "ReadFiles" } } } }));
        locations = new RuntimeLocations(cli.Folders, new PeerCredentials(), cli.Environment.Variable);
        RuntimeDaemon runtime = new(new RuntimeHostFactory(), locations, new Mock<IProcessHardening>().Object, TextWriter.Null, "9.9.9");
        daemon = runtime.Run(new RuntimeHostOptions { RuntimeName = "default", Headless = true, Folders = cli.Folders }, stop.Token).AsTask();
        string socket = locations.SocketPath("default");
        for (int attempt = 0; attempt < 400 && !File.Exists(socket); attempt++)
        {
            await Task.Delay(25);
        }

        Assert.True(File.Exists(socket), "the runtime did not come up");
    }

    public async Task DisposeAsync()
    {
        await stop.CancelAsync();
        await daemon.WaitAsync(TimeSpan.FromSeconds(20));
        cli.Dispose();
    }

    private string Put(string name, string content)
    {
        string path = cli.Write(name, content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    private string Normalize(string text)
        => text.Replace("\r\n", "\n", StringComparison.Ordinal);

    private async Task<int> Instances()
    {
        await using IIpcClient client = new IIpcClient.Factory().Create();
        await client.Connect(locations.SocketPath("default"));
        return (await client.Call("list"))!["instances"]!.AsArray().Count;
    }

    [Fact]
    public async Task TheScriptRunsInTheRuntimeAndGivesItsOutputAndExitCode()
    {
        Put("tool.ctrl", """
            function Main(name: String, ...rest: List<String>) -> ExitCode
              Print("hello {name}")
              Console.WriteError("careful {rest.Length}")
              Print(Path.Absolute("here"))
              return .Failure
            """);

        CliResult result = await cli.Run("--daemon", "tool.ctrl", "you", "a", "b");

        Assert.Equal(1, result.Exit);
        Assert.Equal($"hello you\n{Path.Combine(cli.Work, "here")}\n", Normalize(result.Output));
        Assert.Equal("careful 2\n", Normalize(result.Error));
        Assert.Equal(0, await Instances());
    }

    [Fact]
    public async Task AChangedScriptIsReadAgain()
    {
        Put("tool.ctrl", "Print(\"one\")\n");
        CliResult first = await cli.Run("--daemon", "tool.ctrl");
        Put("tool.ctrl", "Print(\"two\")\n");

        CliResult second = await cli.Run("--daemon", "tool.ctrl");

        Assert.Equal("one\n", Normalize(first.Output));
        Assert.Equal("two\n", Normalize(second.Output));
    }

    [Fact]
    public async Task RunsAtTheSameTimeKeepTheirOutputApart()
    {
        Put("tool.ctrl", """
            application
              Name: "apart"

            function Main(name: String)
              for index in 0..50
                Print("{name} {index}")
            """);

        CliResult[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(run => cli.Run("--daemon", "tool.ctrl", $"run{run}")));
        Assert.True(results.All(result => result.Exit == 0), string.Join("|", results.Select(result => $"{result.Exit} {result.Error}")));

        for (int run = 0; run < results.Length; run++)
        {
            Assert.Equal(string.Concat(Enumerable.Range(0, 50).Select(index => $"run{run} {index}\n")), Normalize(results[run].Output));
        }
    }

    [Fact]
    public async Task AFileWithErrorsIsRefusedWithItsDiagnostics()
    {
        Put("broken.ctrl", "Print(missing)\n");

        CliResult result = await cli.Run("--daemon", "broken.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("missing", result.Error);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task AnUncaughtErrorIsShownOnce()
    {
        Put("fail.ctrl", "throw Error(ErrorKind.UserError, \"boom\")\n");

        CliResult result = await cli.Run("--daemon", "fail.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.True(result.Error.Contains("boom", StringComparison.Ordinal), result.Error);
        Assert.Single(Normalize(result.Error).Split('\n'), line => line.Contains("boom", StringComparison.Ordinal));
    }

    [Fact]
    public async Task StoppingInterruptsTheScript()
    {
        string file = Put("wait.ctrl", "Print(\"started\")\nSleep(10m)\n");
        await using IIpcClient client = new IIpcClient.Factory().Create();
        await client.Connect(locations.SocketPath("default"));
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        client.Notified += (_, _) => started.TrySetResult();
        Task<JsonNode?> running = client.Call("exec", new JsonObject { ["file"] = file }).AsTask();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(20));

        await client.Call("exec.stop");

        Assert.NotNull((await running.WaitAsync(TimeSpan.FromSeconds(20)))!["exitCode"]);
    }
}
