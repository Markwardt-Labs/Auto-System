namespace Markwardt.ControlScript;

/// <summary>
/// A cached computed `derive` declaration.
/// </summary>
internal sealed record DeriveDeclarationSyntax : StatementSyntax
{
    /// <summary>
    /// The derived value name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The expression or block value.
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
