namespace Markwardt.ControlScript;

/// <summary>
/// How an instance ended.
/// </summary>
internal sealed record InstanceOutcome
{
    /// <summary>
    /// Gets the final status, <see cref="InstanceStatus.Stopped"/> or <see cref="InstanceStatus.Failed"/>.
    /// </summary>
    public required InstanceStatus Status { get; init; }

    /// <summary>
    /// Gets the exit code from 0 to 255.
    /// </summary>
    public required int ExitCode { get; init; }

    /// <summary>
    /// Gets the result set by <c>Runtime.SetResult</c> or returned from <c>Main</c>, or <see langword="null" />.
    /// </summary>
    public ScriptValue? Result { get; init; }

    /// <summary>
    /// Gets the error that ended the instance, or <see langword="null" />.
    /// </summary>
    public ErrorValue? Error { get; init; }
}
