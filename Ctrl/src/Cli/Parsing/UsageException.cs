namespace Markwardt.ControlScript;

/// <summary>
/// The command line is malformed. The message is printed with the usage and the exit code is 64.
/// </summary>
/// <param name="message">What is wrong.</param>
internal sealed class UsageException(string message) : Exception(message)
{
    /// <summary>
    /// Gets the usage line to print after the message, or null.
    /// </summary>
    public string? Usage { get; init; }
}
