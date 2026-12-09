namespace Markwardt.ControlScript;

/// <summary>
/// Files were dropped on the window.
/// </summary>
internal sealed record FileDropEvent : WindowEvent
{
    /// <summary>
    /// Gets the dropped paths.
    /// </summary>
    public required IReadOnlyList<string> Paths { get; init; }

    /// <summary>
    /// Gets the horizontal drop coordinate.
    /// </summary>
    public required double X { get; init; }

    /// <summary>
    /// Gets the vertical drop coordinate.
    /// </summary>
    public required double Y { get; init; }
}
