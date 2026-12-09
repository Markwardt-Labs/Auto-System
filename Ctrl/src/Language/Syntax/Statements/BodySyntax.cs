namespace Markwardt.ControlScript;

/// <summary>
/// The body of a function, handler, loop or branch: an indented block or an inline `=&gt; statement`.
/// </summary>
internal sealed record BodySyntax : SyntaxNode
{
    /// <summary>
    /// The statements of the body, exactly one for an inline body.
    /// </summary>
    public required IReadOnlyList<StatementSyntax> Statements { get; init; }

    /// <summary>
    /// True when the body was written inline after `=&gt;` or `then`.
    /// </summary>
    public bool IsInline { get; init; }
}
