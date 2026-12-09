namespace Markwardt.ControlScript;

/// <summary>
/// Options of the scene inspector.
/// </summary>
internal sealed record InspectOptions
{
    /// <summary>
    /// Gets a value indicating whether nodes the last layout did not place (closed menu items, the content of inactive tabs) are included.
    /// </summary>
    public bool IncludeUnplaced { get; init; }

    /// <summary>
    /// Gets the deepest level to describe (the root is level 0), or null for no limit.
    /// </summary>
    public int? MaximumDepth { get; init; }

    /// <summary>
    /// Gets the longest text printed before it is cut with an ellipsis.
    /// </summary>
    public int MaximumTextLength { get; init; } = 80;
}
