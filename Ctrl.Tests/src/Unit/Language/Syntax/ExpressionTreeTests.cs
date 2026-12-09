namespace Markwardt.ControlScript.Tests;

public sealed class ExpressionTreeTests
{
    private readonly ParserFixture fixture = new();

    [Fact]
    public void MultiplicationBindsTighterThanAddition()
    {
        BinaryExpressionSyntax sum = Assert.IsType<BinaryExpressionSyntax>(fixture.ParseExpression("a + b * c"));

        Assert.Equal(BinaryOperator.Add, sum.Operator);
        Assert.Equal("a", Assert.IsType<NameExpressionSyntax>(sum.Left).Name);
        Assert.Equal(BinaryOperator.Multiply, Assert.IsType<BinaryExpressionSyntax>(sum.Right).Operator);
    }

    [Fact]
    public void SubtractionIsLeftAssociative()
    {
        BinaryExpressionSyntax outer = Assert.IsType<BinaryExpressionSyntax>(fixture.ParseExpression("a - b - c"));

        Assert.Equal(BinaryOperator.Subtract, Assert.IsType<BinaryExpressionSyntax>(outer.Left).Operator);
        Assert.Equal("c", Assert.IsType<NameExpressionSyntax>(outer.Right).Name);
    }

    [Fact]
    public void PowerIsRightAssociativeAndBindsTighterThanUnaryMinus()
    {
        UnaryExpressionSyntax negated = Assert.IsType<UnaryExpressionSyntax>(fixture.ParseExpression("-2 ** 2"));
        BinaryExpressionSyntax power = Assert.IsType<BinaryExpressionSyntax>(negated.Operand);
        BinaryExpressionSyntax chain = Assert.IsType<BinaryExpressionSyntax>(fixture.ParseExpression("a ** b ** c"));

        Assert.Equal(BinaryOperator.Power, power.Operator);
        Assert.Equal(BinaryOperator.Power, Assert.IsType<BinaryExpressionSyntax>(chain.Right).Operator);
    }

    [Fact]
    public void LogicalOperatorsFollowTheTable()
    {
        BinaryExpressionSyntax coalesce = Assert.IsType<BinaryExpressionSyntax>(fixture.ParseExpression("a ?? b || c && d == e"));

        Assert.Equal(BinaryOperator.Coalesce, coalesce.Operator);
        BinaryExpressionSyntax or = Assert.IsType<BinaryExpressionSyntax>(coalesce.Right);
        Assert.Equal(BinaryOperator.Or, or.Operator);
        BinaryExpressionSyntax and = Assert.IsType<BinaryExpressionSyntax>(or.Right);
        Assert.Equal(BinaryOperator.And, and.Operator);
        Assert.Equal(BinaryOperator.Equal, Assert.IsType<BinaryExpressionSyntax>(and.Right).Operator);
    }

    [Fact]
    public void PipelineIsTheLowestBinaryOperator()
    {
        BinaryExpressionSyntax pipe = Assert.IsType<BinaryExpressionSyntax>(fixture.ParseExpression("a ?? b |> f |> g(1)"));

        Assert.Equal(BinaryOperator.Pipe, pipe.Operator);
        Assert.IsType<CallExpressionSyntax>(pipe.Right);
        Assert.Equal(BinaryOperator.Pipe, Assert.IsType<BinaryExpressionSyntax>(pipe.Left).Operator);
    }

    [Fact]
    public void RangeSitsBetweenAdditionAndComparison()
    {
        BinaryExpressionSyntax comparison = Assert.IsType<BinaryExpressionSyntax>(fixture.ParseExpression("x in 1 + 1..=n"));

        Assert.Equal(BinaryOperator.In, comparison.Operator);
        RangeExpressionSyntax range = Assert.IsType<RangeExpressionSyntax>(comparison.Right);
        Assert.True(range.IsInclusive);
        Assert.IsType<BinaryExpressionSyntax>(range.Start);
    }

    [Fact]
    public void TypeTestHasATypeOperand()
    {
        IsExpressionSyntax test = Assert.IsType<IsExpressionSyntax>(fixture.ParseExpression("a is String? | Integer"));

        UnionTypeSyntax union = Assert.IsType<UnionTypeSyntax>(test.Type);
        Assert.True(Assert.IsType<NamedTypeSyntax>(union.Members[0]).IsNullable);
    }

    [Fact]
    public void PostfixOperatorsChainLeftToRight()
    {
        CallExpressionSyntax call = Assert.IsType<CallExpressionSyntax>(fixture.ParseExpression("a?.b[0]?.(1)"));

        Assert.True(call.IsOptional);
        IndexExpressionSyntax index = Assert.IsType<IndexExpressionSyntax>(call.Callee);
        MemberExpressionSyntax member = Assert.IsType<MemberExpressionSyntax>(index.Target);
        Assert.True(member.IsOptional);
        Assert.Equal("b", member.Name);
    }

    [Theory]
    [InlineData("a[1..3]", false, false)]
    [InlineData("a[..2]", true, false)]
    [InlineData("a[2..]", false, true)]
    [InlineData("a[..]", true, true)]
    public void SlicesMayBeOpenAtEitherEnd(string text, bool openStart, bool openEnd)
    {
        SliceExpressionSyntax slice = Assert.IsType<SliceExpressionSyntax>(fixture.ParseExpression(text));

        Assert.Equal(openStart, slice.Range.Start is null);
        Assert.Equal(openEnd, slice.Range.End is null);
    }

    [Fact]
    public void ReservedWordsAreMemberNames()
        => Assert.Equal("from", Assert.IsType<MemberExpressionSyntax>(fixture.ParseExpression("data.from")).Name);

    [Fact]
    public void InlineIfChainsToTheRight()
    {
        AssignmentSyntax assignment = Assert.IsType<AssignmentSyntax>(Assert.Single(fixture.ParseStatements("x = if a then 1 else if b then 2 else 3\n")));
        InlineIfExpressionSyntax outer = Assert.IsType<InlineIfExpressionSyntax>(assignment.Value);

        InlineIfExpressionSyntax inner = Assert.IsType<InlineIfExpressionSyntax>(outer.Else);
        Assert.Equal(3, Assert.IsType<IntegerLiteralSyntax>(inner.Else).Value);
    }

    [Fact]
    public void LambdasHaveParametersAndABody()
    {
        LambdaExpressionSyntax single = Assert.IsType<LambdaExpressionSyntax>(fixture.ParseExpression("x => x + 1"));
        LambdaExpressionSyntax pair = Assert.IsType<LambdaExpressionSyntax>(fixture.ParseExpression("(a, b = 2) => a"));
        LambdaExpressionSyntax none = Assert.IsType<LambdaExpressionSyntax>(fixture.ParseExpression("() => 1"));

        Assert.Equal("x", Assert.Single(single.Parameters).Name);
        Assert.Equal(["a", "b"], pair.Parameters.Select(parameter => parameter.Name));
        Assert.NotNull(pair.Parameters[1].Default);
        Assert.Empty(none.Parameters);
    }

    [Fact]
    public void ImplicitParameterAndEnumerationShorthandHaveOwnNodes()
    {
        CallExpressionSyntax call = Assert.IsType<CallExpressionSyntax>(fixture.ParseExpression("items.Where(!_.Done)"));

        UnaryExpressionSyntax not = Assert.IsType<UnaryExpressionSyntax>(Assert.Single(call.Arguments).Value);
        MemberExpressionSyntax member = Assert.IsType<MemberExpressionSyntax>(not.Operand);
        Assert.IsType<ImplicitParameterSyntax>(member.Target);
        Assert.Equal("Center", Assert.IsType<EnumerationShorthandSyntax>(fixture.ParseExpression("x == .Center") is BinaryExpressionSyntax binary ? binary.Right : null).Name);
    }

    [Fact]
    public void CallArgumentsKeepNamesAndSpreads()
    {
        CallExpressionSyntax call = Assert.IsType<CallExpressionSyntax>(fixture.ParseExpression("F(1, ...rest, timeout: 5Seconds)"));
        CallExpressionSyntax spreadLast = Assert.IsType<CallExpressionSyntax>(fixture.ParseExpression("F(...a, b: 1)"));

        Assert.Equal(3, call.Arguments.Count);
        Assert.Null(call.Arguments[0].Name);
        Assert.IsType<SpreadSyntax>(call.Arguments[1].Value);
        Assert.Equal("timeout", call.Arguments[2].Name);
        Assert.IsType<DurationLiteralSyntax>(call.Arguments[2].Value);
        Assert.Equal(2, spreadLast.Arguments.Count);
    }

    [Fact]
    public void MapCallsDesugarBareNamesToShorthandEntries()
    {
        CallExpressionSyntax call = Assert.IsType<CallExpressionSyntax>(fixture.ParseExpression("Map(mount, size: 1, ...others, attempts)"));

        Assert.Equal("mount", call.Arguments[0].Name);
        Assert.True(call.Arguments[0].IsShorthand);
        Assert.False(call.Arguments[1].IsShorthand);
        Assert.IsType<SpreadSyntax>(call.Arguments[2].Value);
        Assert.Equal("attempts", call.Arguments[3].Name);
    }

    [Fact]
    public void ListsHoldElementsAndSpreads()
    {
        ListExpressionSyntax list = Assert.IsType<ListExpressionSyntax>(fixture.ParseExpression("[1, ...rest, 3,]"));

        Assert.Equal(3, list.Elements.Count);
        Assert.IsType<SpreadSyntax>(list.Elements[1]);
    }

    [Fact]
    public void NumberLiteralsAreDecoded()
    {
        Assert.Equal(1000, Assert.IsType<IntegerLiteralSyntax>(fixture.ParseExpression("1_000")).Value);
        Assert.Equal(255, Assert.IsType<IntegerLiteralSyntax>(fixture.ParseExpression("0xFF")).Value);
        Assert.Equal(10, Assert.IsType<IntegerLiteralSyntax>(fixture.ParseExpression("0b1010")).Value);
        Assert.Equal(0.0025, Assert.IsType<FloatLiteralSyntax>(fixture.ParseExpression("2.5e-3")).Value);
        Assert.Equal(1000.0, Assert.IsType<FloatLiteralSyntax>(fixture.ParseExpression("1e3")).Value);
        Assert.Equal(long.MaxValue, Assert.IsType<IntegerLiteralSyntax>(fixture.ParseExpression("9223372036854775807")).Value);
    }

    [Fact]
    public void DurationPercentAndColorLiteralsAreDecoded()
    {
        DurationLiteralSyntax duration = Assert.IsType<DurationLiteralSyntax>(fixture.ParseExpression("1.5Seconds"));
        DurationLiteralSyntax singular = Assert.IsType<DurationLiteralSyntax>(fixture.ParseExpression("1Hour"));
        ColorLiteralSyntax short3 = Assert.IsType<ColorLiteralSyntax>(fixture.ParseExpression("#f80"));
        ColorLiteralSyntax long8 = Assert.IsType<ColorLiteralSyntax>(fixture.ParseExpression("#3b82f680"));

        Assert.Equal((1.5m, DurationUnit.Seconds), (duration.Amount, duration.Unit));
        Assert.Equal(DurationUnit.Hours, singular.Unit);
        Assert.Equal(50m, Assert.IsType<PercentLiteralSyntax>(fixture.ParseExpression("50%")).Value);
        Assert.Equal((0xFF, 0x88, 0x00, 0xFF), (short3.Red, short3.Green, short3.Blue, short3.Alpha));
        Assert.Equal((0x3B, 0x82, 0xF6, 0x80), (long8.Red, long8.Green, long8.Blue, long8.Alpha));
    }

    [Fact]
    public void BooleanAndNullLiteralsAreLiterals()
    {
        Assert.True(Assert.IsType<BooleanLiteralSyntax>(fixture.ParseExpression("true")).Value);
        Assert.False(Assert.IsType<BooleanLiteralSyntax>(fixture.ParseExpression("false")).Value);
        Assert.IsType<NullLiteralSyntax>(fixture.ParseExpression("null"));
    }

    [Fact]
    public void InterpolatedStringsAreSplitIntoTextAndExpressionParts()
    {
        StringLiteralSyntax text = Assert.IsType<StringLiteralSyntax>(fixture.ParseExpression("\"Hello {name ?? \"Unknown\"}!\""));

        Assert.Collection(
            text.Parts,
            part => Assert.Equal("Hello ", Assert.IsType<TextPartSyntax>(part).Text),
            part =>
            {
                BinaryExpressionSyntax inner = Assert.IsType<BinaryExpressionSyntax>(Assert.IsType<InterpolationPartSyntax>(part).Expression);
                Assert.Equal(BinaryOperator.Coalesce, inner.Operator);
                Assert.IsType<StringLiteralSyntax>(inner.Right);
            },
            part => Assert.Equal("!", Assert.IsType<TextPartSyntax>(part).Text));
    }

    [Fact]
    public void RawStringsAndCommandsHaveTheirOwnNodes()
    {
        StringLiteralSyntax raw = Assert.IsType<StringLiteralSyntax>(fixture.ParseExpression("r\"C:\\{x}\""));
        CommandLiteralSyntax command = Assert.IsType<CommandLiteralSyntax>(fixture.ParseExpression("`ls {path} {!flags}`"));

        Assert.True(raw.IsRaw);
        Assert.Equal("C:\\{x}", Assert.IsType<TextPartSyntax>(Assert.Single(raw.Parts)).Text);
        Assert.Equal(4, command.Parts.Count);
        Assert.True(Assert.IsType<InterpolationPartSyntax>(command.Parts[3]).IsRaw);
    }

    [Fact]
    public void ErrorInsideAnInterpolationIsLocatedInsideTheString()
    {
        ParseResult result = fixture.Parse("x = \"a {1 +} b\"\n", ParseMode.Statements);

        Diagnostic diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(1, diagnostic.Span.Line);
        Assert.Equal(12, diagnostic.Span.Column);
    }

    [Fact]
    public void ExpressionSpansCoverTheirTokens()
    {
        ExpressionSyntax expression = fixture.ParseExpression("alpha + beta.gamma(1)");

        Assert.Equal((1, 1, 1, 22), (expression.Span.Line, expression.Span.Column, expression.Span.EndLine, expression.Span.EndColumn));
        BinaryExpressionSyntax sum = Assert.IsType<BinaryExpressionSyntax>(expression);
        Assert.Equal((1, 9, 1, 22), (sum.Right.Span.Line, sum.Right.Span.Column, sum.Right.Span.EndLine, sum.Right.Span.EndColumn));
    }
}
