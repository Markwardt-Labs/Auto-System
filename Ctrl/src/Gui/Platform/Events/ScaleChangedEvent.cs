namespace Markwardt.ControlScript;

/// <summary>
/// The high-DPI scale of the window changed.
/// </summary>
internal sealed record ScaleChangedEvent : WindowEvent
{
    /// <summary>
    /// Gets the new scale.
    /// </summary>
    public required double Scale { get; init; }
}
