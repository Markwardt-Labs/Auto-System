namespace Markwardt.ControlScript;

/// <summary>
/// The window gained or lost keyboard focus.
/// </summary>
internal sealed record FocusEvent : WindowEvent
{
    /// <summary>
    /// Gets a flag that is true when focus was gained.
    /// </summary>
    public required bool Gained { get; init; }
}
