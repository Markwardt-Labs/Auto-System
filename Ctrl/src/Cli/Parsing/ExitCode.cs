namespace Markwardt.ControlScript;

/// <summary>
/// The exit codes of the command line, other than an instance's own exit code.
/// </summary>
internal enum ExitCode
{
    /// <summary>
    /// The command succeeded.
    /// </summary>
    Success = 0,

    /// <summary>
    /// A command that inspects files found problems, or a script failed with an uncaught error.
    /// </summary>
    Failure = 1,

    /// <summary>
    /// The flags or arguments do not fit the command, or the arguments do not fit <c>Main</c>.
    /// </summary>
    Usage = 64,

    /// <summary>
    /// The runtime could not be reached or started.
    /// </summary>
    Unreachable = 69,

    /// <summary>
    /// The operation was refused with a <c>PermissionError</c>.
    /// </summary>
    Declined = 77,

    /// <summary>
    /// A wait timed out.
    /// </summary>
    Timeout = 124,
}
