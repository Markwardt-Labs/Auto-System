namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of one command line tool.
/// </summary>
internal sealed record DesktopToolResult
{
    /// <summary>
    /// Gets the exit code.
    /// </summary>
    public required int ExitCode { get; init; }

    /// <summary>
    /// Gets what the tool wrote to standard output.
    /// </summary>
    public string Output { get; init; } = string.Empty;

    /// <summary>
    /// Gets what the tool wrote to error output.
    /// </summary>
    public string Error { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether the tool exited with 0.
    /// </summary>
    public bool Success => ExitCode == 0;
}

/// <summary>
/// Runs the standard desktop command line tools (<c>xdotool</c>, <c>wmctrl</c>, <c>xprop</c> and the like) for the runtime itself.
/// </summary>
internal interface IDesktopTools
{
    /// <summary>
    /// Tells whether a tool is installed.
    /// </summary>
    /// <param name="tool">The program name.</param>
    /// <returns>Whether it is on the path.</returns>
    bool Has(string tool);

    /// <summary>
    /// Runs a tool to its end.
    /// </summary>
    /// <param name="tool">The program name.</param>
    /// <param name="arguments">The arguments, passed without a shell.</param>
    /// <param name="cancellation">Kills the tool when cancelled.</param>
    /// <returns>The outcome; a tool that cannot be started or times out is reported with exit code 127 or 124.</returns>
    ValueTask<DesktopToolResult> Run(string tool, IReadOnlyList<string> arguments, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="runner">Starts processes.</param>
/// <param name="environment">The runtime's environment, from which the display variables are taken.</param>
internal sealed class DesktopTools(IProcessRunner runner, IReadOnlyDictionary<string, string> environment) : IDesktopTools
{
    private readonly IChildProcessScope scope = new ChildProcessScope();
    private readonly TimeSpan timeout = TimeSpan.FromSeconds(20);
    private readonly List<string> variables = ["PATH", "HOME", "DISPLAY", "XAUTHORITY", "WAYLAND_DISPLAY", "XDG_SESSION_TYPE", "XDG_CURRENT_DESKTOP", "XDG_RUNTIME_DIR", "XDG_DATA_DIRS", "XDG_CONFIG_HOME", "DBUS_SESSION_BUS_ADDRESS", "LANG", "LC_ALL", "LC_CTYPE", "TMPDIR"];

    private Dictionary<string, string> Environment()
        => variables.Where(environment.ContainsKey).ToDictionary(name => name, name => environment[name], StringComparer.Ordinal);

    /// <inheritdoc />
    public bool Has(string tool)
        => runner.FindExecutable(tool, environment.GetValueOrDefault("PATH")) is not null;

    /// <inheritdoc />
    public async ValueTask<DesktopToolResult> Run(string tool, IReadOnlyList<string> arguments, CancellationToken cancellation = default)
    {
        try
        {
            ProcessOutcome outcome = await runner.Run(new ProcessSpec { Command = [tool, .. arguments], WorkingDirectory = "/", Environment = Environment(), Timeout = timeout, MaximumOutput = 4 * 1024 * 1024 }, scope, cancellation);
            return new DesktopToolResult { ExitCode = outcome.TimedOut ? 124 : outcome.ExitCode, Output = outcome.Output, Error = outcome.ErrorOutput };
        }
        catch (ScriptException exception) when (exception.Error.Kind.Name == "ProcessError")
        {
            return new DesktopToolResult { ExitCode = 127, Error = exception.Message };
        }
    }
}
