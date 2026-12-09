namespace Markwardt.ControlScript;

/// <summary>
/// The life cycle of a script task.
/// </summary>
internal enum TaskState
{
    /// <summary>
    /// Created but its first slice has not started.
    /// </summary>
    Pending,

    /// <summary>
    /// Started and not yet finished, possibly suspended.
    /// </summary>
    Running,

    /// <summary>
    /// Finished with a result.
    /// </summary>
    Succeeded,

    /// <summary>
    /// Finished by throwing an error that is not a cancellation.
    /// </summary>
    Failed,

    /// <summary>
    /// Finished because it was cancelled.
    /// </summary>
    Cancelled,
}
