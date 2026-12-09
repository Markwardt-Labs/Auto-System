namespace Markwardt.ControlScript;

/// <summary>
/// An input method is composing text that is not committed yet.
/// </summary>
internal sealed record TextEditingEvent : WindowEvent
{
    /// <summary>
    /// Gets the composition text, empty when composition ended.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the start of the selection inside the composition.
    /// </summary>
    public required int Start { get; init; }

    /// <summary>
    /// Gets the length of the selection inside the composition.
    /// </summary>
    public required int Length { get; init; }
}
