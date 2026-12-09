namespace Markwardt.ControlScript;

/// <summary>
/// The items of an indented block and the range the block covers.
/// </summary>
/// <typeparam name="TItem">The type of the items.</typeparam>
internal sealed record ParsedBlock<TItem>
{
    /// <summary>
    /// The items in source order.
    /// </summary>
    public required IReadOnlyList<TItem> Items { get; init; }

    /// <summary>
    /// The range from the first to the last token of the block.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
