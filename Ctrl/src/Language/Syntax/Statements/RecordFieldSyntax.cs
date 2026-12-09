namespace Markwardt.ControlScript;

/// <summary>
/// A field of a record.
/// </summary>
internal sealed record RecordFieldSyntax : SyntaxNode
{
    /// <summary>
    /// The field name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The field annotation.
    /// </summary>
    public required TypeSyntax Type { get; init; }

    /// <summary>
    /// True when marked `key`.
    /// </summary>
    public bool IsKey { get; init; }

    /// <summary>
    /// The default value, if any.
    /// </summary>
    public ExpressionSyntax? Default { get; init; }

    /// <summary>
    /// The old field name after `formerly`.
    /// </summary>
    public string? FormerName { get; init; }

    /// <summary>
    /// The doc comment lines attached to the field.
    /// </summary>
    public string? Documentation { get; init; }
}
