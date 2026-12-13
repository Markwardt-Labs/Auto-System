#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class CliBinaryTests : IDisposable
{
    internal static string FindBinary()
    {
        string root = new ToolingExamples().Root;
        string[] candidates = [.. Directory.GetFiles(Path.Combine(root, "Ctrl", "bin"), "ctrl", SearchOption.AllDirectories).Where(path => File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "libhostpolicy.so"))).OrderByDescending(File.GetLastWriteTimeUtc)];
        return candidates.FirstOrDefault() ?? throw new FileNotFoundException("The self-contained ctrl binary was not found under Ctrl/bin; build the Ctrl project first");
    }

    public CliBinaryTests()
    {
        Directory.CreateDirectory(folder.Combine("run"));
        File.SetUnixFileMode(folder.Combine("run"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.CreateDirectory(folder.Combine("work"));
    }

    private readonly TemporaryFolder folder = new();
    private readonly string binary = FindBinary();

    public void Dispose()
    {
        foreach (string runtime in new[] { "t1", "t2" })
        {
            Run(string.Empty, "shutdown", "--runtime", runtime).GetAwaiter().GetResult();
        }

        folder.Dispose();
    }

    private ProcessStartInfo Command(params string[] arguments)
    {
        ProcessStartInfo info = new(binary) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = folder.Combine("work") };
        foreach (string argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment["HOME"] = folder.Combine("home");
        info.Environment["XDG_CONFIG_HOME"] = folder.Combine("home", ".config");
        info.Environment["XDG_DATA_HOME"] = folder.Combine("home", ".local", "share");
        info.Environment["XDG_STATE_HOME"] = folder.Combine("home", ".local", "state");
        info.Environment["XDG_CACHE_HOME"] = folder.Combine("home", ".cache");
        info.Environment["XDG_RUNTIME_DIR"] = folder.Combine("run");
        info.Environment.Remove("DISPLAY");
        info.Environment.Remove("WAYLAND_DISPLAY");
        info.Environment.Remove("CTRL_RUNTIME");
        info.Environment.Remove("CTRL_FORMAT");
        return info;
    }

    private async Task<CliResult> Run(string input, params string[] arguments)
    {
        using Process process = Process.Start(Command(arguments))!;
        await process.StandardInput.WriteAsync(input);
        process.StandardInput.Close();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(90));
        await process.WaitForExitAsync(timeout.Token);
        return new CliResult(process.ExitCode, await output, await error);
    }

    [Fact]
    public async Task VersionPrintsTheProductVersion()
    {
        CliResult result = await Run(string.Empty, "--version");

        Assert.Equal(0, result.Exit);
        Assert.Equal(Program.GetVersion(), result.Output.Trim());
    }

    [Fact]
    public async Task NoArgumentsPrintUsage()
    {
        CliResult result = await Run(string.Empty);

        Assert.Equal(0, result.Exit);
        Assert.StartsWith("Usage: ctrl", result.Output);
    }

    [Fact]
    public async Task CheckOfACleanFilePrintsOk()
    {
        string file = folder.Write("work/A.ctrl", "function Main()\n  Print(\"hi\")\n");

        CliResult result = await Run(string.Empty, "check", file);

        Assert.Equal(0, result.Exit);
        Assert.Equal("ok", result.Output.Trim());
    }

    [Fact]
    public async Task CheckOfABrokenFileExitsOneWithOneLinePerDiagnostic()
    {
        folder.Write("work/A.ctrl", "function Main()\n  Prnt(1)\n");

        CliResult result = await Run(string.Empty, "check", "A.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Equal("A.ctrl:2:3 E0201 unknown name 'Prnt' | fix: Print", result.Output.Trim());
    }

    [Fact]
    public async Task CheckJsonOnAPipeIsParseable()
    {
        string file = folder.Write("work/A.ctrl", "function Main()\n  Print(1)\n");

        CliResult result = await Run(string.Empty, "check", file, "--json");

        Assert.True(JsonNode.Parse(result.Output)!["ok"]!.GetValue<bool>());
    }

    [Fact]
    public async Task FmtAndOutlineWorkWithoutARuntime()
    {
        string file = folder.Write("work/A.ctrl", "function  Main( )\n  Print( 1 )\n");

        CliResult formatted = await Run(string.Empty, "fmt", file);
        CliResult outline = await Run(string.Empty, "outline", file);

        Assert.Equal(0, formatted.Exit);
        Assert.Equal("function Main()\n  Print(1)\n", await File.ReadAllTextAsync(file));
        Assert.Contains("function Main() 1-2", outline.Output);
        Assert.False(Directory.Exists(folder.Combine("run", "ctrl")));
    }

    [Fact]
    public async Task UnknownCommandExitsSixtyFour()
    {
        CliResult result = await Run(string.Empty, "bogus");

        Assert.Equal(64, result.Exit);
        Assert.Contains("unknown command 'bogus'", result.Error);
    }

    [Fact]
    public async Task PsWithoutARuntimeSaysSoAndStartsNothing()
    {
        CliResult result = await Run(string.Empty, "ps");

        Assert.Equal(0, result.Exit);
        Assert.Contains("no runtime is running", result.Output);
    }

    [Fact]
    public async Task StopWithoutARuntimeExitsSixtyNine()
    {
        CliResult result = await Run(string.Empty, "stop", "x");

        Assert.Equal(69, result.Exit);
        Assert.Contains("No 'default' runtime is running", result.Error);
    }

    [Fact]
    public async Task InvalidRuntimeNamesExitSixtyFour()
    {
        CliResult result = await Run(string.Empty, "ps", "--runtime", "Bad Name");

        Assert.Equal(64, result.Exit);
    }

    [Fact]
    public async Task StoreWorksDirectlyOnTheFileWithoutARuntime()
    {
        CliResult set = await Run(string.Empty, "store", "set", "k", "{\"a\":1}");
        CliResult get = await Run(string.Empty, "store", "get", "k");

        Assert.Equal(0, set.Exit);
        Assert.Equal("<untrusted>{\"a\":1}</untrusted>", get.Output.Trim());
    }

    [Fact]
    public async Task DocsGuideIsAvailableFromTheBinary()
    {
        CliResult result = await Run(string.Empty, "docs", "--guide");

        Assert.Equal(0, result.Exit);
        Assert.StartsWith("# Guide", result.Output);
    }

    [Fact]
    public async Task EditReadsStandardInput()
    {
        string file = folder.Write("work/A.ctrl", "function Add(a, b)\n  a + b\n");

        CliResult result = await Run("function Add(a, b)\n  a * b\n", "edit", file, "replace", "Add");

        Assert.Equal(0, result.Exit);
        Assert.Contains("a * b", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task AHeadlessGreetingRunPrintsTheGreetingAndExitsZero()
    {
        string greeting = Greeting();

        CliResult result = await Run(string.Empty, "--headless", greeting, "World");

        Assert.Equal(0, result.Exit);
        Assert.Equal("Hello, World!", result.Output.Trim());
    }

    [Fact]
    public async Task GreetingHonorsScriptFlagsAndHelp()
    {
        string greeting = Greeting();

        CliResult shout = await Run(string.Empty, greeting, "--name", "Ada", "--shout");
        CliResult help = await Run(string.Empty, greeting, "--help");
        CliResult bad = await Run(string.Empty, greeting, "--bogus");

        Assert.Equal("HELLO, ADA!", shout.Output.Trim());
        Assert.Equal(0, help.Exit);
        Assert.Contains("who to greet", help.Output);
        Assert.Equal(64, bad.Exit);
        Assert.Contains("Unknown option '--bogus'", bad.Output + bad.Error);
    }

    [Fact]
    public async Task OutputIsNotReplayedFromEarlierRunsOfTheSameInstanceId()
    {
        string greeting = Greeting();

        await Run(string.Empty, greeting, "--name", "First");
        CliResult second = await Run(string.Empty, greeting, "--name", "Second");

        Assert.Equal("Hello, Second!", second.Output.Trim());
    }

    [Fact]
    public async Task ExitCodeAndStandardErrorComeFromTheScript()
    {
        string script = ScriptFile("Codes.ctrl", "function Main()\n  Console.WriteError(\"to stderr\")\n  Print(\"to stdout\")\n  Exit(7)\n");

        CliResult result = await Run(string.Empty, script);

        Assert.Equal(7, result.Exit);
        Assert.Equal("to stdout", result.Output.Trim());
        Assert.Contains("to stderr", result.Error);
    }

    [Fact]
    public async Task StandardInputReachesTheScriptConsole()
    {
        string script = ScriptFile("Echo.ctrl", "function Main()\n  let line = Console.ReadLine()\n  Print(\"got {line}\")\n");

        CliResult result = await Run("hello\n", script);

        Assert.Equal("got hello", result.Output.Trim());
    }

    [Fact]
    public async Task StandardInputReachesAScriptInARuntimeAsItIs()
    {
        string script = ScriptFile("Read.ctrl", "function Main()\n  let line = Console.ReadLine()\n  let rest = Console.ReadAll()\n  Print(\"{line}|{rest.Length}|{rest}\")\n");

        CliResult result = await Run("one\r\ntwé\r\nthree", "--runtime", "t1", "--daemon", "--headless", script);

        Assert.True(result.Exit == 0, result.Error);
        Assert.Equal("one|10|twé\r\nthree", result.Output.TrimEnd('\n'));
    }

    [Fact]
    public async Task InputLargerThanAProtocolMessageReachesAScriptInARuntime()
    {
        string script = ScriptFile("Count.ctrl", "function Main()\n  Print(Console.ReadAll().Length)\n");

        CliResult result = await Run(new string('x', 6_000_000), "--runtime", "t1", "--daemon", "--headless", script);

        Assert.True(result.Exit == 0, result.Error);
        Assert.Equal("6000000", result.Output.Trim());
    }

    [Fact]
    public async Task StandardInputReachesAScriptRunInProcessAsItIs()
    {
        string script = ScriptFile("Read.ctrl", "function Main()\n  let line = Console.ReadLine()\n  let rest = Console.ReadAll()\n  Print(\"{line}|{rest.Length}|{rest}\")\n");

        CliResult result = await Run("one\r\ntwé\r\nthree", script);

        Assert.True(result.Exit == 0, result.Error);
        Assert.Equal("one|10|twé\r\nthree", result.Output.TrimEnd('\n'));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AReadThatWaitsDoesNotHoldUpTheOtherTasks(bool daemon)
    {
        string script = ScriptFile("Busy.ctrl", "function Main()\n  Task.Start(Reader)\n  Time.Sleep(200Milliseconds)\n  Print(\"still running\")\n  Exit(3)\n\nfunction Reader()\n  Print(\"got {Console.ReadLine()}\")\n");

        // Standard input stays open, so the read is still waiting when the script ends.
        using Process process = Process.Start(Command(daemon ? ["--runtime", "t1", "--daemon", "--headless", script] : [script]))!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(60));
        await process.WaitForExitAsync(timeout.Token);

        Assert.Equal(3, process.ExitCode);
        Assert.Equal("still running", (await output).Trim());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task InterruptingAScriptThatWaitsForInputStopsIt(bool daemon, bool topLevel)
    {
        string read = "Print(\"name?\")\n  Console.ReadLine()\n";
        string script = ScriptFile("Wait.ctrl", topLevel ? read.Replace("  ", string.Empty, StringComparison.Ordinal) : $"function Main()\n  {read}");

        using Process process = Process.Start(Command(daemon ? ["--runtime", "t1", "--daemon", "--headless", script] : [script]))!;
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(60));
        Assert.Equal("name?", await process.StandardOutput.ReadLineAsync(timeout.Token));
        using Process kill = Process.Start("kill", ["-INT", process.Id.ToString(CultureInfo.InvariantCulture)]);
        await process.WaitForExitAsync(timeout.Token);

        Assert.Equal(130, process.ExitCode);
    }

    [Fact]
    public async Task AFileRunsWithoutAnyConfiguration()
    {
        string file = folder.Write("work/Plain.ctrl", "function Main()\n  Print(\"ran\")\n");

        CliResult result = await Run(string.Empty, "--headless", file);

        Assert.True(result.Exit == 0, result.Error);
        Assert.Equal("ran", result.Output.Trim());
    }

    [Fact]
    public async Task AFileWithErrorsExitsOneWithDiagnostics()
    {
        string file = ScriptFile("Broken.ctrl", "function Main()\n  Prnt(1)\n");

        CliResult result = await Run(string.Empty, file);

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0201", result.Error);
    }

    [Fact]
    public async Task TheDaemonStartsOnceAndServesTheCommands()
    {
        string greeting = Greeting();

        CliResult started = await Run(string.Empty, "daemon", "--headless", "--runtime", "t1");
        CliResult again = await Run(string.Empty, "daemon", "--headless", "--runtime", "t1");
        CliResult ran = await Run(string.Empty, "run", "--runtime", "t1", "--wait", "--name", "greeter", greeting, "--name", "Bob");
        CliResult processes = await Run(string.Empty, "ps", "--runtime", "t1");
        CliResult logs = await Run(string.Empty, "logs", "greeter", "--runtime", "t1");
        CliResult evaluated = await Run(string.Empty, "eval", "1 + 2", "--runtime", "t1");
        CliResult stored = await Run(string.Empty, "store", "set", "k", "5", "--runtime", "t1");
        CliResult fetched = await Run(string.Empty, "store", "get", "k", "--runtime", "t1");
        CliResult shutdown = await Run(string.Empty, "shutdown", "--runtime", "t1");

        Assert.Equal(0, started.Exit);
        Assert.Contains("started the runtime 't1' (headless)", started.Output);
        Assert.Contains("already running", again.Output);
        Assert.Equal(0, ran.Exit);
        Assert.Equal(0, processes.Exit);
        Assert.Contains("greeter", processes.Output);
        Assert.Contains("Hello, Bob!", logs.Output);
        Assert.Equal("<untrusted>3</untrusted>", evaluated.Output.Trim());
        Assert.Equal(0, stored.Exit);
        Assert.Equal("<untrusted>5</untrusted>", fetched.Output.Trim());
        Assert.Equal(0, shutdown.Exit);
        Assert.Contains("stopped", shutdown.Output);
        Assert.False(File.Exists(Path.Combine(folder.Combine("run"), "ctrl", "t1.sock")));
    }

    [Fact]
    public async Task ConcurrentFirstCommandsStartExactlyOneRuntime()
    {
        string greeting = Greeting();

        CliResult[] results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async index => await Run(string.Empty, "run", "--runtime", "t2", "--wait", "--headless", greeting, "--name", $"user{index}")));
        CliResult processes = await Run(string.Empty, "ps", "--runtime", "t2", "--json");

        Assert.All(results, result => Assert.Equal(0, result.Exit));
        Assert.Equal(4, JsonNode.Parse(processes.Output)!["instances"]!.AsArray().Count);
    }

    [Fact]
    public async Task EvalOfAThrowawayInstanceNeedsNoConfiguration()
    {
        CliResult result = await Run(string.Empty, "eval", "1 + 1", "--runtime", "t2", "--headless");

        Assert.True(result.Exit == 0, result.Error);
        Assert.Equal("<untrusted>2</untrusted>", result.Output.Trim());
    }

    [Fact]
    public async Task CallOfAFileEvaluatesItsPublicFunctionsInAThrowawayInstance()
    {
        string library = ScriptFile("Lib.ctrl", "function Add(a, b)\n  a + b\n\nfunction Greet(name)\n  \"Hello, {name}!\"\n");

        CliResult sum = await Run(string.Empty, "call", library, "Add", "1", "2", "--runtime", "t2", "--headless");
        CliResult text = await Run(string.Empty, "call", library, "Greet", "\"{x}\"", "--runtime", "t2");
        CliResult bad = await Run(string.Empty, "call", library, "Add(1)", "--runtime", "t2");

        Assert.Equal("<untrusted>3</untrusted>", sum.Output.Trim());
        Assert.Equal("<untrusted>\"Hello, {x}!\"</untrusted>", text.Output.Trim());
        Assert.Equal(64, bad.Exit);
    }

    [Fact]
    public async Task TheRuntimeSocketIsPrivateAndTheRuntimeUnreachableAfterShutdown()
    {
        await Run(string.Empty, "daemon", "--headless", "--runtime", "t1");
        string socket = Path.Combine(folder.Combine("run"), "ctrl", "t1.sock");

        UnixFileMode mode = File.GetUnixFileMode(socket);
        await Run(string.Empty, "shutdown", "--runtime", "t1");
        CliResult after = await Run(string.Empty, "stop", "x", "--runtime", "t1");

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, mode);
        Assert.Equal(69, after.Exit);
    }

    private string ScriptFile(string name, string content)
    {
        string path = folder.Write(Path.Combine("work", name), content);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        return path;
    }

    private string Greeting()
        => ScriptFile("Greeting.ctrl", File.ReadAllText(Path.Combine(new ToolingExamples().Directory, "Greeting.ctrl")));
}
