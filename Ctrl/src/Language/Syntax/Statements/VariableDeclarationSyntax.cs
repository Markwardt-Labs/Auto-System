namespace Markwardt.ControlScript;

/// <summary>
/// A `let` or `constant` declaration.
/// </summary>
internal sealed record VariableDeclarationSyntax : StatementSyntax
{
    /// <summary>
    /// True for `constant`, false for `let`.
    /// </summary>
    public required bool IsConstant { get; init; }

    /// <summary>
    /// The declared pattern, usually a binding.
    /// </summary>
    public required PatternSyntax Pattern { get; init; }

    /// <summary>
    /// The annotation, if written.
    /// </summary>
    public TypeSyntax? Type { get; init; }

    /// <summary>
    /// The initial value. A block value is a `BlockExpressionSyntax`.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }

    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The doc comment lines attached to the declaration.
    /// </summary>
    public string? Documentation { get; init; }
}
