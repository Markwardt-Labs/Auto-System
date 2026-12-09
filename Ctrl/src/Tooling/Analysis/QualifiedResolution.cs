namespace Markwardt.ControlScript;

/// <summary>
/// What a name that a declaration writes, such as <c>Card</c> or <c>Kit.Card</c>, resolves to.
/// </summary>
internal sealed record QualifiedResolution
{
    /// <summary>
    /// Gets the symbol, or null when nothing has the name.
    /// </summary>
    public Symbol? Symbol { get; init; }

    /// <summary>
    /// Gets the span of the last part of the name.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// Gets a value indicating whether the problem, if any, needs no further diagnostic.
    /// </summary>
    public bool IsSettled { get; init; }
}
