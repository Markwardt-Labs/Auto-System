#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

internal sealed record CliResult(int Exit, string Output, string Error);

internal sealed class FakeEnvironment(string workingDirectory, bool hasDisplay = false) : ICommandEnvironment
{
    public Dictionary<string, string> Variables { get; } = [];

    public string WorkingDirectory { get; } = workingDirectory;

    public bool HasDisplay { get; } = hasDisplay;

    public string? Variable(string name)
        => Variables.GetValueOrDefault(name);
}

internal sealed class CliHarness : IDisposable
{
    public CliHarness(bool terminal = false, bool display = false, CliServiceOverrides? overrides = null)
    {
        Terminal = terminal;
        Work = Folder.Combine("work");
        Directory.CreateDirectory(Work);
        Environment = new FakeEnvironment(Work, display);
        Environment.Variables["HOME"] = Folder.Combine("home");
        Environment.Variables["XDG_CONFIG_HOME"] = Folder.Combine("home", ".config");
        Environment.Variables["XDG_DATA_HOME"] = Folder.Combine("home", ".local", "share");
        Environment.Variables["XDG_STATE_HOME"] = Folder.Combine("home", ".local", "state");
        Environment.Variables["XDG_CACHE_HOME"] = Folder.Combine("home", ".cache");
        Directory.CreateDirectory(Folder.Combine("run"));
        File.SetUnixFileMode(Folder.Combine("run"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Environment.Variables["XDG_RUNTIME_DIR"] = Folder.Combine("run");
        Folders = new SystemRuntimeFolders(Environment.Variable);
        this.overrides = overrides;
    }

    private readonly CliServiceOverrides? overrides;

    public TemporaryFolder Folder { get; } = new();

    public string Work { get; }

    public bool Terminal { get; }

    public FakeEnvironment Environment { get; }

    public IRuntimeFolders Folders { get; }

    public string Write(string name, string content)
    {
        string path = System.IO.Path.Combine(Work, name);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }

    public Task<CliResult> Run(params string[] args)
        => RunWithInput(string.Empty, args);

    public async Task<CliResult> RunWithInput(string input, params string[] args)
    {
        StringWriter output = new();
        StringWriter error = new();
        CliServiceOverrides effective = (overrides ?? new CliServiceOverrides()) with { Folders = overrides?.Folders ?? Folders };
        ICommandLine line = new ICommandLine.Factory().Create("9.9.9", Environment, effective);
        int exit = await line.Run(args, new CommandStreams { Output = output, Error = error, Input = new StringReader(input), OutputIsTerminal = Terminal });
        return new CliResult(exit, output.ToString(), error.ToString());
    }

    public void Dispose()
        => Folder.Dispose();
}
