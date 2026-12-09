namespace Markwardt.ControlScript;

/// <summary>
/// A process an instance started, as far as the scope that stops it needs to know.
/// </summary>
internal interface ITrackedProcess
{
    /// <summary>
    /// Gets the operating system process id.
    /// </summary>
    int ProcessId { get; }

    /// <summary>
    /// Gets whether the process has not exited yet.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Gets whether the process survives the instance.
    /// </summary>
    bool IsDetached { get; }

    /// <summary>
    /// Sends a signal to the process and its descendants.
    /// </summary>
    /// <param name="signal">The signal number.</param>
    void SendSignal(int signal);

    /// <summary>
    /// Waits for the process to exit.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing at exit.</returns>
    Task WaitForExit(CancellationToken cancellation = default);
}

/// <summary>
/// Remembers the processes an instance started so that they end with it: terminated, then killed after a grace period.
/// </summary>
internal interface IChildProcessScope
{
    /// <summary>
    /// Gets the number of processes still running.
    /// </summary>
    int RunningCount { get; }

    /// <summary>
    /// Tracks a process; a detached one is not tracked.
    /// </summary>
    /// <param name="process">The process.</param>
    /// <exception cref="ScriptException">A <c>ValueError</c> when the instance already holds the maximum number of child processes.</exception>
    void Add(ITrackedProcess process);

    /// <summary>
    /// Terminates every running child, and kills those still alive after the grace period.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>A task completing when all children ended.</returns>
    ValueTask StopAll(CancellationToken cancellation = default);
}

/// <summary>
/// The default child process scope.
/// </summary>
/// <param name="maximum">The most child processes an instance may hold at once.</param>
/// <param name="grace">How long a terminated child has to exit before it is killed.</param>
internal sealed class ChildProcessScope(int maximum = 32, TimeSpan? grace = null) : IChildProcessScope
{
    private readonly List<ITrackedProcess> processes = [];
    private readonly Lock gate = new();
    private readonly TimeSpan graceTime = grace ?? TimeSpan.FromSeconds(2);

    /// <inheritdoc />
    public int RunningCount
    {
        get
        {
            lock (gate)
            {
                return processes.Count(process => process.IsRunning);
            }
        }
    }

    /// <inheritdoc />
    public void Add(ITrackedProcess process)
    {
        if (process.IsDetached)
        {
            return;
        }

        lock (gate)
        {
            processes.RemoveAll(existing => !existing.IsRunning);
            if (processes.Count >= maximum)
            {
                throw ScriptException.ValueError($"An instance may hold at most {maximum} child processes");
            }

            processes.Add(process);
        }
    }

    /// <inheritdoc />
    public async ValueTask StopAll(CancellationToken cancellation = default)
    {
        List<ITrackedProcess> running;
        lock (gate)
        {
            running = [.. processes.Where(process => process.IsRunning)];
            processes.Clear();
        }

        foreach (ITrackedProcess process in running)
        {
            process.SendSignal(15);
        }

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(graceTime);
        foreach (ITrackedProcess process in running)
        {
            try
            {
                await process.WaitForExit(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        foreach (ITrackedProcess process in running.Where(process => process.IsRunning))
        {
            process.SendSignal(9);
        }
    }
}
