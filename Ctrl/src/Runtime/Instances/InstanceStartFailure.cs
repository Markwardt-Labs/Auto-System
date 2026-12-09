namespace Markwardt.ControlScript;

/// <summary>
/// Why an instance could not be started.
/// </summary>
internal enum InstanceStartFailure
{
    /// <summary>
    /// The file or something it imports cannot be read, parsed or analyzed without errors.
    /// </summary>
    Diagnostics,

    /// <summary>
    /// The user declined approval, or the runtime cannot ask for it.
    /// </summary>
    ApprovalDeclined,

    /// <summary>
    /// The file does not exist.
    /// </summary>
    NotFound,

    /// <summary>
    /// A limit was hit: too many children, too deep, or the runtime is shutting down.
    /// </summary>
    LimitExceeded,

    /// <summary>
    /// The top-level code of the script failed.
    /// </summary>
    Failed,
}
