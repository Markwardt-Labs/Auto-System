#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the host layer runs on

namespace Markwardt.ControlScript;

/// <summary>
/// A process that was started and is being observed.
/// </summary>
internal interface IRunningProcess : ITrackedProcess
{
    /// <summary>
    /// Gets the exit code, or <see langword="null" /> while the process runs.
    /// </summary>
    int? ExitCode { get; }

    /// <summary>
    /// Reads the next line of standard output (or of both outputs when they are merged).
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The line, or <see langword="null" /> at the end of the output.</returns>
    ValueTask<string?> NextLine(CancellationToken cancellation = default);

    /// <summary>
    /// Reads the next line of error output.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The line, or <see langword="null" /> at the end of the output.</returns>
    ValueTask<string?> NextErrorLine(CancellationToken cancellation = default);

    /// <summary>
    /// Writes text to standard input.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the text is written.</returns>
    ValueTask Write(string text, CancellationToken cancellation = default);

    /// <summary>
    /// Closes standard input.
    /// </summary>
    void CloseInput();

    /// <summary>
    /// Waits for the process to exit.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>How the process ended, without collected output.</returns>
    ValueTask<ProcessOutcome> Wait(CancellationToken cancellation = default);

    /// <summary>
    /// Sends a signal to the process and its descendants.
    /// </summary>
    /// <param name="signal">The <c>Signal</c> member name.</param>
    void Kill(string signal);
}

/// <summary>
/// Starts and runs processes.
/// </summary>
internal interface IProcessRunner
{
    /// <summary>
    /// Runs a process to its end, collecting its output.
    /// </summary>
    /// <param name="spec">What to run.</param>
    /// <param name="scope">The scope that ends the process with the instance.</param>
    /// <param name="cancellation">Kills the process when cancelled.</param>
    /// <returns>How it ended and what it wrote.</returns>
    ValueTask<ProcessOutcome> Run(ProcessSpec spec, IChildProcessScope scope, CancellationToken cancellation = default);

    /// <summary>
    /// Starts a process without waiting for it.
    /// </summary>
    /// <param name="spec">What to run.</param>
    /// <param name="scope">The scope that ends the process with the instance.</param>
    /// <returns>The running process.</returns>
    IRunningProcess Start(ProcessSpec spec, IChildProcessScope scope);

    /// <summary>
    /// Finds an executable on a <c>PATH</c>.
    /// </summary>
    /// <param name="name">A program name, or a path.</param>
    /// <param name="searchPath">The colon separated folders, or <see langword="null" /> for the runtime's.</param>
    /// <returns>The absolute path, or <see langword="null" />.</returns>
    string? FindExecutable(string name, string? searchPath = null);
}

/// <summary>
/// The default runner on <see cref="System.Diagnostics.Process"/>.
/// </summary>
/// <param name="signals">Sends signals to processes.</param>
internal sealed class ProcessRunner(ISignalSender signals) : IProcessRunner
{
    private IReadOnlyList<string> Resolve(IReadOnlyList<string> command, IReadOnlyDictionary<string, string> environment)
    {
        string? program = FindExecutable(command[0], environment.GetValueOrDefault("PATH"));
        return program is null ? throw ScriptException.ProcessError($"Cannot start '{command[0]}': no such executable", MapValue.Of([new("Program", command[0])])) : [program, .. command.Skip(1)];
    }

    private System.Diagnostics.Process Launch(ProcessSpec spec)
    {
        IReadOnlyList<string> command = Resolve(spec.Command, spec.Environment);
        System.Diagnostics.ProcessStartInfo info = new(command[0])
        {
            WorkingDirectory = spec.WorkingDirectory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        foreach (string argument in command.Skip(1))
        {
            info.ArgumentList.Add(argument);
        }

        info.Environment.Clear();
        foreach (KeyValuePair<string, string> variable in spec.Environment)
        {
            info.Environment[variable.Key] = variable.Value;
        }

        try
        {
            return System.Diagnostics.Process.Start(info) ?? throw ScriptException.ProcessError($"Cannot start '{spec.Command[0]}'");
        }
        catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            throw ScriptException.ProcessError($"Cannot start '{spec.Command[0]}': {exception.Message}", MapValue.Of([new("Program", spec.Command[0])]));
        }
    }

    /// <inheritdoc />
    public IRunningProcess Start(ProcessSpec spec, IChildProcessScope scope)
        => Begin(spec, scope, false);

    private RunningProcess Begin(ProcessSpec spec, IChildProcessScope scope, bool collect)
    {
        if (!Directory.Exists(spec.WorkingDirectory))
        {
            throw ScriptException.ProcessError($"The working directory '{spec.WorkingDirectory}' does not exist");
        }

        System.Diagnostics.Process process = Launch(spec);
        RunningProcess running = new(process, spec, signals, collect);
        try
        {
            scope.Add(running);
        }
        catch (ScriptException)
        {
            running.SendSignal(9);
            throw;
        }

        return running;
    }

    /// <inheritdoc />
    public async ValueTask<ProcessOutcome> Run(ProcessSpec spec, IChildProcessScope scope, CancellationToken cancellation = default)
    {
        RunningProcess running = Begin(spec, scope, true);
        bool timedOut = false;
        try
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            if (spec.Timeout is TimeSpan timeout)
            {
                limit.CancelAfter(timeout);
            }

            // Not awaited: a process that does not read its input would hold the write, and with it the timeout, for as long as it runs.
            _ = Feed(running, spec.Input, limit.Token);
            try
            {
                await running.Exit.WaitAsync(limit.Token);
            }
            catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
            {
                timedOut = true;
                running.Kill("Kill");
                await running.Exit;
            }
        }
        catch (OperationCanceledException)
        {
            running.Kill("Kill");
            throw;
        }

        await Task.WhenAny(running.OutputDone, Task.Delay(TimeSpan.FromSeconds(1), CancellationToken.None));
        return running.Outcome(running.CollectedOutput, running.CollectedError, timedOut);
    }

    private async Task Feed(RunningProcess running, string? input, CancellationToken cancellation = default)
    {
        if (input is not null)
        {
            try
            {
                await running.Write(input, cancellation);
            }
            catch (Exception exception) when (exception is ScriptException or OperationCanceledException)
            {
            }
        }

        running.CloseInput();
    }

    /// <inheritdoc />
    public string? FindExecutable(string name, string? searchPath = null)
    {
        bool IsExecutable(string path)
            => File.Exists(path) && (File.GetUnixFileMode(path) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;

        if (name.Contains('/', StringComparison.Ordinal))
        {
            string full = Path.GetFullPath(name);
            return IsExecutable(full) ? full : null;
        }

        string path = searchPath ?? Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (string folder in path.Split(':', StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(folder, name);
            if (IsExecutable(candidate))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }
}
