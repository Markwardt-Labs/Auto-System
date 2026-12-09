namespace Markwardt.ControlScript;

/// <summary>
/// A parameter of a function, component, window, handler, template or lambda.
/// </summary>
internal sealed record ParameterSyntax : SyntaxNode
{
    /// <summary>
    /// The parameter name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// True for a rest parameter written `...name`.
    /// </summary>
    public bool IsRest { get; init; }

    /// <summary>
    /// The annotation, if written.
    /// </summary>
    public TypeSyntax? Type { get; init; }

    /// <summary>
    /// The default value, if written.
    /// </summary>
    public ExpressionSyntax? Default { get; init; }

    /// <summary>
    /// The doc comment lines attached to the parameter.
    /// </summary>
    public string? Documentation { get; init; }
}
