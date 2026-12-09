namespace Markwardt.ControlScript;

/// <summary>
/// The working state of one child while a flex container is solved.
/// </summary>
internal sealed class FlexItem
{
    /// <summary>
    /// Gets the child node.
    /// </summary>
    public required SceneNode Node { get; init; }

    /// <summary>
    /// Gets the margin before the border box along the main axis.
    /// </summary>
    public double MarginMainStart { get; init; }

    /// <summary>
    /// Gets the margin after the border box along the main axis.
    /// </summary>
    public double MarginMainEnd { get; init; }

    /// <summary>
    /// Gets the margin before the border box along the cross axis.
    /// </summary>
    public double MarginCrossStart { get; init; }

    /// <summary>
    /// Gets the margin after the border box along the cross axis.
    /// </summary>
    public double MarginCrossEnd { get; init; }

    /// <summary>
    /// Gets the flex base size (border box).
    /// </summary>
    public double Basis { get; init; }

    /// <summary>
    /// Gets the smallest main size.
    /// </summary>
    public double MinimumMain { get; init; }

    /// <summary>
    /// Gets the largest main size.
    /// </summary>
    public double MaximumMain { get; init; } = double.PositiveInfinity;

    /// <summary>
    /// Gets the grow factor.
    /// </summary>
    public double Grow { get; init; }

    /// <summary>
    /// Gets the shrink factor.
    /// </summary>
    public double Shrink { get; init; }

    /// <summary>
    /// Gets the cross axis alignment.
    /// </summary>
    public SceneAlignment Align { get; init; }

    /// <summary>
    /// Gets the cross size imposed before the line is known (an explicit size or a fit to the container), or null.
    /// </summary>
    public double? FixedCross { get; init; }

    /// <summary>
    /// Gets a value indicating whether the item stretches to the line's cross size.
    /// </summary>
    public bool Stretches { get; init; }

    /// <summary>
    /// Gets the basis clamped to the minimum and maximum.
    /// </summary>
    public double Hypothetical => Math.Clamp(Basis, MinimumMain, Math.Max(MinimumMain, MaximumMain));

    /// <summary>
    /// Gets the sum of both main margins.
    /// </summary>
    public double MainMargins => MarginMainStart + MarginMainEnd;

    /// <summary>
    /// Gets the sum of both cross margins.
    /// </summary>
    public double CrossMargins => MarginCrossStart + MarginCrossEnd;

    /// <summary>
    /// Gets or sets the final main size (border box).
    /// </summary>
    public double Main { get; set; }

    /// <summary>
    /// Gets or sets the final cross size (border box).
    /// </summary>
    public double Cross { get; set; }

    /// <summary>
    /// Gets or sets the main axis position relative to the content box.
    /// </summary>
    public double MainPosition { get; set; }

    /// <summary>
    /// Gets or sets the cross axis position relative to the content box.
    /// </summary>
    public double CrossPosition { get; set; }
}
