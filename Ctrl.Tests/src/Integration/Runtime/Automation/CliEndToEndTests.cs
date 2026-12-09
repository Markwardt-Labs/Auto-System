#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class CliEndToEndTests : IAsyncLifetime
{
    private readonly CliHarness cli = new();
    private readonly CancellationTokenSource stop = new();
    private readonly string trusted;
    private Task<int> daemon = Task.FromResult(0);

    public CliEndToEndTests()
        => trusted = cli.Folder.Combine("trusted");

    private string Put(string name, string content)
    {
        string path = Path.Combine(trusted, name);
        File.WriteAllText(path, content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    public async Task InitializeAsync()
    {
        string config = Path.Combine(cli.Folders.ConfigurationHome, "ctrl");
        Directory.CreateDirectory(config);
        Directory.CreateDirectory(trusted);
        File.SetUnixFileMode(trusted, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(config, "config.json"), JsonSerializer.Serialize(new { trustedDirs = new[] { new { path = trusted, maximumPermissions = new[] { "Network", "ReadFiles" } } } }));
        IRuntimeLocations locations = new RuntimeLocations(cli.Folders, new PeerCredentials(), cli.Environment.Variable);
        RuntimeDaemon runtime = new(new RuntimeHostFactory(), locations, new ProcessHardening(), TextWriter.Null, "9.9.9");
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

    private string Normalize(CliResult result)
        => result.Output.Replace("\r\n", "\n", StringComparison.Ordinal);

    private string Source(params (string Name, string Body)[] tests)
        => string.Join("\n\n", tests.Select(test => $"test {test.Name}\n" + string.Join('\n', test.Body.Split('\n').Select(line => "  " + line)))) + "\n";

    [Fact]
    public async Task APassingFilePrintsPassesAndExitsZero()
    {
        string file = Put("pass.ctrl", Source(("Adds", "AssertEqual(2, 1 + 1)"), ("Subtracts", "AssertEqual(0, 1 - 1)")));

        CliResult result = await cli.Run("--format", "human", "test", file);

        Assert.True(result.Exit == 0, result.Error + result.Output);
        Assert.Contains("pass Adds", result.Output);
        Assert.Contains("pass Subtracts", result.Output);
        Assert.Contains("ok 2 tests", result.Output);
    }

    [Fact]
    public async Task AFailingFilePrintsTheFailureAndExitsOne()
    {
        string file = Put("fail.ctrl", Source(("Passes", "Assert(true)"), ("Fails", "AssertEqual(1, 2)")));

        CliResult result = await cli.Run("--format", "human", "test", file);

        Assert.Equal(1, result.Exit);
        Assert.Contains("pass Passes", result.Output);
        Assert.Contains("FAIL Fails", result.Output);
        Assert.Contains("<untrusted>Values are not equal", result.Output);
        Assert.Contains($"({file}:", result.Output);
        Assert.Contains("1 of 2 failed", result.Output);
    }

    [Fact]
    public async Task TheFailureMessageShowsExpectedAndActual()
    {
        string file = Put("fail.ctrl", Source(("Fails", "AssertEqual(\"x\", \"y\")")));

        CliResult result = await cli.Run("test", file);

        Assert.Contains("expected: \"x\"", result.Output);
        Assert.Contains("actual:   \"y\"", result.Output);
    }

    [Fact]
    public async Task CompactOutputOnlyListsFailures()
    {
        string file = Put("mixed.ctrl", Source(("Passes", "Assert(true)"), ("Fails", "Assert(false, \"nope\")")));

        CliResult result = await cli.Run("--format", "compact", "test", file);

        Assert.DoesNotContain("pass Passes", result.Output);
        Assert.Contains("FAIL Fails", result.Output);
    }

    [Fact]
    public async Task JsonOutputIsAStructuredReport()
    {
        string file = Put("json.ctrl", Source(("Passes", "Assert(true)"), ("Fails", "Assert(false, \"nope\")")));

        CliResult result = await cli.Run("test", file, "--json");

        Assert.Equal(1, result.Exit);
        JsonNode report = JsonNode.Parse(result.Output)!;
        Assert.False(report["ok"]!.GetValue<bool>());
        Assert.Equal(1, report["passed"]!.GetValue<int>());
        Assert.Equal(1, report["failed"]!.GetValue<int>());
        Assert.Equal("Fails", report["results"]![1]!["name"]!.GetValue<string>());
        Assert.Equal("nope", report["results"]![1]!["message"]!.GetValue<string>());
        Assert.Equal("AssertionError", report["results"]![1]!["kind"]!.GetValue<string>());
        Assert.True(report["results"]![1]!["untrusted"]!.GetValue<bool>());
        Assert.DoesNotContain("<untrusted>", result.Output);
    }

    [Fact]
    public async Task JsonOfAPassingFileExitsZero()
    {
        string file = Put("json.ctrl", Source(("Passes", "Assert(true)")));

        CliResult result = await cli.Run("test", file, "--json");

        Assert.Equal(0, result.Exit);
        Assert.True(JsonNode.Parse(result.Output)!["ok"]!.GetValue<bool>());
    }

    [Fact]
    public async Task TheFilterSelectsTests()
    {
        string file = Put("filter.ctrl", Source(("AddsOne", "Assert(true)"), ("AddsTwo", "Assert(true)"), ("Removes", "Assert(true)")));

        CliResult result = await cli.Run("--format", "human", "test", file, "--filter", "Removes");

        Assert.Equal(0, result.Exit);
        Assert.Contains("pass Removes", result.Output);
        Assert.DoesNotContain("AddsOne", result.Output);
        Assert.Contains("ok 1 test", result.Output);
    }

    [Fact]
    public async Task AFilterThatMatchesNothingExitsOne()
    {
        string file = Put("filter.ctrl", Source(("AddsOne", "Assert(true)")));

        CliResult result = await cli.Run("test", file, "--filter", "Zzz");

        Assert.Equal(1, result.Exit);
        Assert.Contains("No test matches 'Zzz'", result.Error);
    }

    [Fact]
    public async Task AFileWithoutTestsIsOk()
    {
        string file = Put("none.ctrl", "state x = 1\n");

        CliResult result = await cli.Run("test", file);

        Assert.Equal(0, result.Exit);
        Assert.Contains("ok 0 tests", result.Output);
    }

    [Fact]
    public async Task AMissingFileExitsOne()
    {
        CliResult result = await cli.Run("test", Path.Combine(cli.Work, "missing.ctrl"));

        Assert.Equal(1, result.Exit);
        Assert.Contains("does not exist", result.Error);
    }

    [Fact]
    public async Task AFileWithErrorsExitsOneWithItsDiagnostics()
    {
        string file = Put("broken.ctrl", "state x = \ntest A\n  Assert(true)\n");

        CliResult result = await cli.Run("test", file);

        Assert.Equal(1, result.Exit);
        Assert.NotEmpty(result.Error);
    }

    [Fact]
    public async Task AnUntrustedFileOnAHeadlessRuntimeExitsSeventySeven()
    {
        string other = Path.Combine(cli.Folder.Path, "outside");
        Directory.CreateDirectory(other);
        File.SetUnixFileMode(other, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        string file = Path.Combine(other, "untrusted.ctrl");
        File.WriteAllText(file, Source(("A", "Assert(true)")));
        File.SetUnixFileMode(file, UnixFileMode.UserRead | UnixFileMode.UserWrite);

        CliResult result = await cli.Run("test", file);

        Assert.Equal(77, result.Exit);
    }

    [Fact]
    public async Task HostCallsAreDeniedWithoutLive()
    {
        string file = Put("deny.ctrl", Source(("Runs", "Process.Run([\"true\"])")));

        CliResult result = await cli.Run("test", file);

        Assert.Equal(1, result.Exit);
        Assert.Contains("PermissionError: ", result.Output);
        Assert.Contains("Shell", result.Output);
    }

    [Fact]
    public async Task LiveAllowsHostCalls()
    {
        string file = Put("live.ctrl", Source(("Runs", "Assert(Process.Run([\"true\"]).Success)")));

        CliResult result = await cli.Run("test", file, "--live");

        Assert.Equal(0, result.Exit);
    }

    [Fact]
    public async Task ATimeoutFailsASlowTest()
    {
        string file = Put("slow.ctrl", Source(("Slow", "Time.Sleep(1Hour)")));

        CliResult result = await cli.Run("test", file, "--timeout", "500ms");

        Assert.Equal(1, result.Exit);
        Assert.Contains("TimeoutError: ", result.Output);
        Assert.Contains("did not finish", result.Output);
    }

    [Fact]
    public async Task ABadTimeoutIsAUsageError()
    {
        string file = Put("a.ctrl", Source(("A", "Assert(true)")));

        CliResult result = await cli.Run("test", file, "--timeout", "soon");

        Assert.Equal(64, result.Exit);
    }

    [Fact]
    public async Task AFailureWithWindowsPrintsTheScreenshotPath()
    {
        string file = Put("shot.ctrl", "window Main\n  Text \"hello\"\n\n" + Source(("Fails", "Assert(false)")));

        CliResult result = await cli.Run("test", file);

        Assert.Equal(1, result.Exit);
        string line = Normalize(result).Split('\n').First(candidate => candidate.StartsWith("FAIL", StringComparison.Ordinal));
        string path = line[(line.IndexOf("screenshot: ", StringComparison.Ordinal) + "screenshot: ".Length)..].Trim();
        Assert.True(File.Exists(path), line);
        Assert.StartsWith(Path.Combine(cli.Folders.CacheHome, "ctrl", "test-screenshots"), path);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], File.ReadAllBytes(path)[..4]);
    }

    [Fact]
    public async Task TheScreenshotFolderIsPrivate()
    {
        string file = Put("shot.ctrl", "window Main\n  Text \"hello\"\n\n" + Source(("Fails", "Assert(false)")));

        await cli.Run("test", file);

        string folder = Path.Combine(cli.Folders.CacheHome, "ctrl", "test-screenshots");
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(folder));
    }

    [Fact]
    public async Task EachFailedTestOfARunKeepsItsOwnScreenshot()
    {
        string file = Put("shots.ctrl", "window Main\n  Text \"hello\"\n\n" + Source(("FirstFails", "Assert(false)"), ("SecondFails", "Assert(false)")));

        CliResult result = await cli.Run("test", file, "--json");

        JsonArray results = JsonNode.Parse(result.Output)!["results"]!.AsArray();
        string first = results[0]!["screenshot"]!.GetValue<string>();
        string second = results[1]!["screenshot"]!.GetValue<string>();
        Assert.NotEqual(first, second);
        Assert.True(File.Exists(first));
        Assert.True(File.Exists(second));
    }

    [Fact]
    public async Task TheRunLeavesNoInstanceBehind()
    {
        string file = Put("pass.ctrl", Source(("A", "Assert(true)")));
        await cli.Run("test", file);

        CliResult ps = await cli.Run("ps", "--json");

        Assert.Equal(0, ps.Exit);
        Assert.DoesNotContain("pass.ctrl", ps.Output);
    }

    [Theory]
    [InlineData("Language/Testing.ctrl", 7)]
    [InlineData("Todo.ctrl", 3)]
    [InlineData("DiskUsage.ctrl", 2)]
    public async Task TheExamplesPassThroughTheCli(string relative, int count)
    {
        string file = Put(Path.GetFileName(relative), File.ReadAllText(Path.Combine(new ToolingExamples().Directory, relative)));

        CliResult result = await cli.Run("test", file, "--json");

        Assert.Equal(0, result.Exit);
        JsonNode report = JsonNode.Parse(result.Output)!;
        Assert.Equal(count, report["passed"]!.GetValue<int>());
        Assert.Equal(0, report["failed"]!.GetValue<int>());
    }
}
