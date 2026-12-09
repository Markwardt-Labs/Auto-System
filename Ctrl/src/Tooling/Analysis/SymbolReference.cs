namespace Markwardt.ControlScript;

/// <summary>
/// A place where a symbol is declared or used.
/// </summary>
internal sealed record SymbolReference
{
    /// <summary>
    /// Gets the symbol.
    /// </summary>
    public required Symbol Symbol { get; init; }

    /// <summary>
    /// Gets the span of the name at this place.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// Gets how the name is used.
    /// </summary>
    public required ReferenceKind Kind { get; init; }

    /// <summary>
    /// Gets the span of the whole statement or item that contains the reference, used to show the line.
    /// </summary>
    public SourceSpan? Context { get; init; }
}
