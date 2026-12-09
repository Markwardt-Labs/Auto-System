namespace Markwardt.ControlScript;

/// <summary>
/// Text was typed or committed by an input method.
/// </summary>
internal sealed record TextInputEvent : WindowEvent
{
    /// <summary>
    /// Gets the text.
    /// </summary>
    public required string Text { get; init; }
}
