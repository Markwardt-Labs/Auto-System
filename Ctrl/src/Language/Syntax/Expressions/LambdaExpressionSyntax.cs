namespace Markwardt.ControlScript;

/// <summary>
/// A lambda expression.
/// </summary>
internal sealed record LambdaExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The parameters.
    /// </summary>
    public required IReadOnlyList<ParameterSyntax> Parameters { get; init; }

    /// <summary>
    /// The single expression body.
    /// </summary>
    public required ExpressionSyntax Body { get; init; }
}
