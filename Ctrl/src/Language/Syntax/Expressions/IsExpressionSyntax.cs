namespace Markwardt.ControlScript;

/// <summary>
/// A type test `value is Type`.
/// </summary>
internal sealed record IsExpressionSyntax : ExpressionSyntax
{
    /// <summary>
    /// The tested value.
    /// </summary>
    public required ExpressionSyntax Operand { get; init; }

    /// <summary>
    /// The tested type.
    /// </summary>
    public required TypeSyntax Type { get; init; }
}
