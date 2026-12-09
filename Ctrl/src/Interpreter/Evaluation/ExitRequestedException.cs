namespace Markwardt.ControlScript;

/// <summary>
/// Thrown by <c>Exit</c> to stop the instance; the host catches it, runs the stop handlers and ends the instance with the code. Scripts cannot catch it, but <c>finally</c> blocks run.
/// </summary>
/// <param name="code">The exit code from 0 to 255.</param>
internal sealed class ExitRequestedException(int code) : Exception($"Exit({code})")
{
    /// <summary>
    /// Gets the exit code.
    /// </summary>
    public int Code { get; } = code;
}
