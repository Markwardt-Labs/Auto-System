namespace Markwardt.ControlScript;

/// <summary>
/// Finds where a call argument uses <c>_</c>, which makes the argument a one-parameter lambda.
/// </summary>
internal interface IImplicitParameters
{
    /// <summary>
    /// Gets whether an argument uses <c>_</c> as a value of its own.
    /// </summary>
    /// <param name="expression">The argument.</param>
    /// <returns>Whether it does.</returns>
    bool Uses(ExpressionSyntax expression);

    /// <summary>
    /// Gets whether the <c>_</c> an argument uses means one that is already bound around it.
    /// </summary>
    /// <param name="expression">The argument.</param>
    /// <returns>Whether it does, when a <c>_</c> is bound.</returns>
    bool ReachesBare(ExpressionSyntax expression);
}

/// <inheritdoc />
internal sealed class ImplicitParameters : IImplicitParameters
{
    private readonly ConcurrentDictionary<SyntaxNode, bool> cache = new(ReferenceEqualityComparer.Instance);

    /// <inheritdoc />
    public bool Uses(ExpressionSyntax expression)
        => cache.GetOrAdd(expression, node => Find((ExpressionSyntax)node));

    /// <inheritdoc />
    public bool ReachesBare(ExpressionSyntax expression)
        => expression is ImplicitParameterSyntax || (expression is CallExpressionSyntax call && !Find(call.Callee) && call.Arguments.Any(argument => ReachesBare(argument.Value)));

    private bool Find(ExpressionSyntax expression)
        => expression switch
        {
            ImplicitParameterSyntax => true,
            CallExpressionSyntax call => Find(call.Callee) || call.Arguments.Any(argument => argument.Value is ImplicitParameterSyntax || (argument.Value is CallExpressionSyntax nested && Find(nested))),
            MemberExpressionSyntax member => Find(member.Target),
            IndexExpressionSyntax index => Find(index.Target) || Find(index.Index),
            SliceExpressionSyntax slice => Find(slice.Target) || Find(slice.Range),
            BinaryExpressionSyntax binary => Find(binary.Left) || Find(binary.Right),
            UnaryExpressionSyntax unary => Find(unary.Operand),
            GroupExpressionSyntax group => Find(group.Inner),
            InlineIfExpressionSyntax conditional => Find(conditional.Condition) || Find(conditional.Then) || (conditional.Else is not null && Find(conditional.Else)),
            IsExpressionSyntax test => Find(test.Operand),
            ListExpressionSyntax list => list.Elements.Any(Find),
            RangeExpressionSyntax range => (range.Start is not null && Find(range.Start)) || (range.End is not null && Find(range.End)),
            SpreadSyntax spread => Find(spread.Operand),
            StringLiteralSyntax text => text.Parts.OfType<InterpolationPartSyntax>().Any(part => Find(part.Expression)),
            CommandLiteralSyntax command => command.Parts.OfType<InterpolationPartSyntax>().Any(part => Find(part.Expression)),
            _ => false,
        };
}
