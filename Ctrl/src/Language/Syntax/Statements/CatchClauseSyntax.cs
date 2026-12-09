namespace Markwardt.ControlScript;

/// <summary>
/// The `catch` clause of a `try` statement.
/// </summary>
internal sealed record CatchClauseSyntax : SyntaxNode
{
    /// <summary>
    /// The error variable name, if written.
    /// </summary>
    public string? VariableName { get; init; }

    /// <summary>
    /// The handler block.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
