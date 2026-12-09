namespace Markwardt.ControlScript;

/// <summary>
/// A function annotation such as `@Exclusive` or `@Debounced(300Milliseconds)`.
/// </summary>
internal sealed record AnnotationSyntax : SyntaxNode
{
    /// <summary>
    /// The annotation name without the `@`.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The arguments, if any.
    /// </summary>
    public IReadOnlyList<ArgumentSyntax> Arguments { get; init; } = [];
}
