namespace Markwardt.ControlScript;

/// <summary>
/// A declared name whose casing does not fit what it declares.
/// </summary>
internal sealed record CasingIssue
{
    /// <summary>
    /// Gets the symbol, or null when the name is not a symbol.
    /// </summary>
    public Symbol? Symbol { get; init; }

    /// <summary>
    /// Gets the declared name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the span of the declared name.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// Gets a value indicating whether the name should be camelCase, as opposed to PascalCase.
    /// </summary>
    public required bool IsCamel { get; init; }

    /// <summary>
    /// Gets what the name declares, such as "a state".
    /// </summary>
    public required string What { get; init; }
}
