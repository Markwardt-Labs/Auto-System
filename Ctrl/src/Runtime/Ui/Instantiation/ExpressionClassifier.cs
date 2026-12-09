namespace Markwardt.ControlScript;

/// <summary>
/// Decides which property expressions need a reactive binding: those that can read states. Constants are applied once.
/// </summary>
internal interface IExpressionClassifier
{
    /// <summary>
    /// Determines whether an expression is a constant that never depends on state: literals, enumeration shorthands, and lists, groups and unary operators of constants.
    /// </summary>
    /// <param name="expression">The expression.</param>
    /// <returns>True for a constant.</returns>
    bool IsConstant(ExpressionSyntax expression);
}

/// <inheritdoc />
internal sealed class ExpressionClassifier : IExpressionClassifier
{
    /// <inheritdoc />
    public bool IsConstant(ExpressionSyntax expression)
        => expression switch
        {
            StringLiteralSyntax text => text.Parts.All(part => part is TextPartSyntax),
            LiteralSyntax => true,
            EnumerationShorthandSyntax => true,
            ListExpressionSyntax list => list.Elements.All(IsConstant),
            GroupExpressionSyntax group => IsConstant(group.Inner),
            UnaryExpressionSyntax unary => IsConstant(unary.Operand),
            _ => false,
        };
}
