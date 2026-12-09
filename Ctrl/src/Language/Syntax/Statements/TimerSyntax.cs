namespace Markwardt.ControlScript;

/// <summary>
/// A `timer` entity.
/// </summary>
internal sealed record TimerSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The timer name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Whether the timer repeats (`every`) or fires once (`after`).
    /// </summary>
    public required TimerMode Mode { get; init; }

    /// <summary>
    /// The interval or delay expression.
    /// </summary>
    public required ExpressionSyntax Interval { get; init; }

    /// <summary>
    /// True when declared `paused`.
    /// </summary>
    public bool IsPaused { get; init; }

    /// <summary>
    /// The tick body.
    /// </summary>
    public required BodySyntax Body { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
