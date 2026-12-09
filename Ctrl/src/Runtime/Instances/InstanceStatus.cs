namespace Markwardt.ControlScript;

/// <summary>
/// Where an instance is in its life. Scripts see <see cref="Starting"/>, <see cref="Running"/>, <see cref="Stopped"/> and <see cref="Failed"/> as the members of the <c>InstanceStatus</c> enumeration, and <see cref="Stopping"/> as <see cref="Running"/>.
/// </summary>
internal enum InstanceStatus
{
    /// <summary>
    /// The program is loading, waiting for approval, or running its top-level code and start handlers.
    /// </summary>
    Starting,

    /// <summary>
    /// The instance is running.
    /// </summary>
    Running,

    /// <summary>
    /// The instance is running its stop handler, cancelling tasks and releasing resources.
    /// </summary>
    Stopping,

    /// <summary>
    /// The instance ended with exit code 0.
    /// </summary>
    Stopped,

    /// <summary>
    /// The instance ended with an uncaught error or a non-zero exit code.
    /// </summary>
    Failed,
}
