namespace Markwardt.ControlScript;

/// <summary>
/// Lets a protocol method ask the runtime to stop.
/// </summary>
internal interface IRuntimeLifetime
{
    /// <summary>
    /// Gets a task that completes when a stop was requested.
    /// </summary>
    Task StopRequested { get; }

    /// <summary>
    /// Requests that the runtime stops after replying to the current request.
    /// </summary>
    void RequestStop();
}

/// <inheritdoc />
internal sealed class RuntimeLifetime : IRuntimeLifetime
{
    private readonly TaskCompletionSource requested = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <inheritdoc />
    public Task StopRequested => requested.Task;

    /// <inheritdoc />
    public void RequestStop()
        => requested.TrySetResult();
}
