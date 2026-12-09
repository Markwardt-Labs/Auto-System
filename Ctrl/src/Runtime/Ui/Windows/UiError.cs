namespace Markwardt.ControlScript;

/// <summary>
/// An error shown as a dismissible notice on the window that owns the failing handler or binding.
/// </summary>
internal sealed record UiError
{
    /// <summary>
    /// Gets what failed.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Gets the message.
    /// </summary>
    public required string Message { get; init; }
}
