namespace Markwardt.ControlScript;

internal sealed partial class FormatSession
{
    private string Slice(SyntaxNode node)
        => parsed.Slice(node.Span.Start.Offset, parsed.End(node));

    private bool HasNewline(int start, int end)
        => end > start && parsed.Slice(start, end).Contains('\n');

    private bool SourceBroken(int openEnd, int closeStart, IEnumerable<SyntaxNode> children)
    {
        int position = openEnd;
        foreach (SyntaxNode child in children)
        {
            if (HasNewline(position, child.Span.Start.Offset))
            {
                return true;
            }

            position = parsed.End(child);
        }

        return HasNewline(position, closeStart);
    }

    private Doc Bracketed(string open, IReadOnlyList<Doc> items, string close, bool forceBreak)
        => items.Count == 0
            ? docs.Text(open + close)
            : docs.Group(
                docs.Concat(docs.Text(open), docs.Indent(docs.Concat(docs.SoftLine(), docs.Join(docs.Concat(docs.Text(","), docs.Line()), items))), docs.Text(close)),
                forceBreak);

    private Doc Expr(ExpressionSyntax expression)
        => expression switch
        {
            NameExpressionSyntax name => docs.Text(name.Name),
            ImplicitParameterSyntax => docs.Text("_"),
            EnumerationShorthandSyntax shorthand => docs.Text("." + shorthand.Name),
            LiteralSyntax => docs.Text(Slice(expression)),
            GroupExpressionSyntax group => GroupDoc(group),
            ListExpressionSyntax list => ListDoc(list),
            UnaryExpressionSyntax unary => docs.Concat(docs.Text(unary.Operator == UnaryOperator.Negate ? "-" : "!"), Expr(unary.Operand)),
            BinaryExpressionSyntax binary => BinaryDoc(binary),
            RangeExpressionSyntax range => RangeDoc(range),
            IsExpressionSyntax isExpression => docs.Concat(Expr(isExpression.Operand), docs.Text(" is "), TypeDoc(isExpression.Type)),
            InlineIfExpressionSyntax inline => InlineIfDoc(inline),
            LambdaExpressionSyntax lambda => LambdaDoc(lambda),
            SpreadSyntax spread => docs.Concat(docs.Text("..."), Expr(spread.Operand)),
            MemberExpressionSyntax or CallExpressionSyntax or IndexExpressionSyntax or SliceExpressionSyntax => ChainDoc(expression),
            _ => docs.Text(Slice(expression)),
        };

    private Doc GroupDoc(GroupExpressionSyntax group)
    {
        int end = parsed.End(group);
        bool broken = SourceBroken(group.Span.Start.Offset + 1, end - 1, [group.Inner]);
        return docs.Group(docs.Concat(docs.Text("("), docs.Indent(docs.Concat(docs.SoftLine(), Expr(group.Inner))), docs.Text(")")), broken);
    }

    private Doc ListDoc(ListExpressionSyntax list)
    {
        bool broken = SourceBroken(list.Span.Start.Offset + 1, parsed.End(list) - 1, list.Elements);
        return Bracketed("[", [.. list.Elements.Select(Expr)], "]", broken);
    }

    private Doc RangeDoc(RangeExpressionSyntax range)
        => docs.Concat(range.Start is null ? docs.Text(string.Empty) : Expr(range.Start), docs.Text(range.IsInclusive ? "..=" : ".."), range.End is null ? docs.Text(string.Empty) : Expr(range.End));

    private Doc InlineIfDoc(InlineIfExpressionSyntax inline)
        => NoBreak(
            docs.Concat(
                docs.Text("if "),
                Expr(inline.Condition),
                docs.Text(" then "),
                Expr(inline.Then),
                inline.Else is null ? docs.Text(string.Empty) : docs.Concat(docs.Text(" else "), Expr(inline.Else))),
            inline);

    private Doc NoBreak(Doc doc, SyntaxNode node)
        => HasNewline(node.Span.Start.Offset, parsed.End(node)) ? doc : docs.Text(printer.PrintFlat(doc));

    private Doc LambdaDoc(LambdaExpressionSyntax lambda)
    {
        bool plain = lambda.Parameters.Count == 1 && lambda.Parameters[0] is { IsRest: false, Type: null, Default: null };
        Doc parameters = plain
            ? docs.Text(lambda.Parameters[0].Name)
            : docs.Concat(docs.Text("("), docs.Join(docs.Text(", "), lambda.Parameters.Select(ParameterDoc)), docs.Text(")"));
        return docs.Concat(parameters, docs.Text(" => "), Expr(lambda.Body));
    }

    private string OperatorText(BinaryOperator op)
        => op switch
        {
            BinaryOperator.Add => "+",
            BinaryOperator.Subtract => "-",
            BinaryOperator.Multiply => "*",
            BinaryOperator.Divide => "/",
            BinaryOperator.Remainder => "%",
            BinaryOperator.Power => "**",
            BinaryOperator.Equal => "==",
            BinaryOperator.NotEqual => "!=",
            BinaryOperator.Less => "<",
            BinaryOperator.LessOrEqual => "<=",
            BinaryOperator.Greater => ">",
            BinaryOperator.GreaterOrEqual => ">=",
            BinaryOperator.In => "in",
            BinaryOperator.And => "&&",
            BinaryOperator.Or => "||",
            BinaryOperator.Coalesce => "??",
            _ => "|>",
        };

    private void Collect(ExpressionSyntax expression, BinaryOperator op, List<ExpressionSyntax> operands)
    {
        if (expression is BinaryExpressionSyntax binary && binary.Operator == op)
        {
            Collect(binary.Left, op, operands);
            Collect(binary.Right, op, operands);
            return;
        }

        operands.Add(expression);
    }

    private Doc BinaryDoc(BinaryExpressionSyntax binary)
    {
        if (binary.Operator is not (BinaryOperator.And or BinaryOperator.Or or BinaryOperator.Coalesce or BinaryOperator.Pipe))
        {
            return docs.Concat(Expr(binary.Left), docs.Text($" {OperatorText(binary.Operator)} "), Expr(binary.Right));
        }

        List<ExpressionSyntax> operands = [];
        Collect(binary, binary.Operator, operands);
        bool broken = false;
        List<Doc> rest = [];
        for (int index = 1; index < operands.Count; index++)
        {
            broken |= HasNewline(parsed.End(operands[index - 1]), operands[index].Span.Start.Offset);
            rest.Add(docs.Concat(docs.Line(), docs.Text(OperatorText(binary.Operator) + " "), Expr(operands[index])));
        }

        return docs.Group(docs.Concat(Expr(operands[0]), docs.Indent(docs.Concat(rest))), broken);
    }

    private Doc ArgumentDoc(ArgumentSyntax argument)
        => argument switch
        {
            { IsShorthand: true } => docs.Text(argument.Name ?? Slice(argument.Value)),
            { Name: { } name } => docs.Concat(docs.Text(name + ": "), Expr(argument.Value)),
            _ => Expr(argument.Value),
        };

    private Doc ArgumentsDoc(IReadOnlyList<ArgumentSyntax> arguments, int openOffset, int closeOffset)
    {
        List<Doc> items = [.. arguments.Select(ArgumentDoc)];
        if (arguments is [{ Name: null, Value: StringLiteralSyntax or CommandLiteralSyntax }])
        {
            return docs.Concat(Text("("), items[0], Text(")"));
        }

        Doc standard = Bracketed("(", items, ")", SourceBroken(openOffset + 1, closeOffset, arguments));
        if (arguments.Count == 0 || !IsHuggable(arguments[^1].Value) || (arguments.Count > 1 && HasNewline(arguments[0].Span.Start.Offset, arguments[^1].Span.Start.Offset)))
        {
            return standard;
        }

        if (items.SkipLast(1).Sum(item => printer.PrintFlat(item).Length + 2) > 50)
        {
            return standard;
        }

        List<Doc> huggedItems = [.. items.SkipLast(1).Select(item => Text(printer.PrintFlat(item))), items[^1]];
        Doc hugged = docs.Concat(Text("("), docs.Join(Text(", "), huggedItems), Text(")"));
        return docs.Choice(standard, hugged);
    }

    private bool BracketsBroken(CallExpressionSyntax call)
    {
        (int open, int close) = CallBrackets(call, call.Callee);
        return SourceBroken(open + 1, close, call.Arguments);
    }

    private bool IsHuggable(ExpressionSyntax expression)
        => expression switch
        {
            CallExpressionSyntax call => call.Arguments.Count > 0 && (call.Arguments.Any(argument => argument.Name is not null || IsHuggable(argument.Value)) || BracketsBroken(call)),
            ListExpressionSyntax list => list.Elements.Any(element => element is CallExpressionSyntax or ListExpressionSyntax),
            LambdaExpressionSyntax lambda => IsHuggable(lambda.Body) || lambda.Body is BinaryExpressionSyntax { Operator: BinaryOperator.And or BinaryOperator.Or or BinaryOperator.Coalesce or BinaryOperator.Pipe },
            _ => false,
        };

    private (int Open, int Close) CallBrackets(SyntaxNode node, ExpressionSyntax callee)
    {
        int calleeEnd = parsed.End(callee);
        int index = parsed.TokenIndexAtOrAfter(calleeEnd);
        int open = index < parsed.Tokens.Count ? parsed.Tokens[index].Span.Start.Offset : calleeEnd;
        return (open, parsed.End(node) - 1);
    }

    private Doc ChainDoc(ExpressionSyntax expression)
    {
        List<ExpressionSyntax> spine = [];
        ExpressionSyntax root = expression;
        while (root is MemberExpressionSyntax or CallExpressionSyntax or IndexExpressionSyntax or SliceExpressionSyntax)
        {
            spine.Add(root);
            root = root switch
            {
                MemberExpressionSyntax member => member.Target,
                CallExpressionSyntax call => call.Callee,
                IndexExpressionSyntax index => index.Target,
                _ => ((SliceExpressionSyntax)root).Target,
            };
        }

        spine.Reverse();
        List<List<ExpressionSyntax>> links = [];
        List<ExpressionSyntax> headSegments = [];
        foreach (ExpressionSyntax segment in spine)
        {
            if (segment is MemberExpressionSyntax)
            {
                links.Add([segment]);
            }
            else if (links.Count == 0)
            {
                headSegments.Add(segment);
            }
            else
            {
                links[^1].Add(segment);
            }
        }

        int firstCall = links.FindIndex(link => link.Exists(segment => segment is CallExpressionSyntax));
        int chainStart = firstCall < 0 ? links.Count : firstCall;
        if (firstCall >= 0 && root is NameExpressionSyntax { Name: [>= 'A' and <= 'Z', ..] } && headSegments.Count == 0)
        {
            chainStart = firstCall + 1;
        }

        List<Doc> head = [Expr(root)];
        head.AddRange(headSegments.Select(SegmentDoc));
        for (int index = 0; index < Math.Min(chainStart, links.Count); index++)
        {
            head.AddRange(links[index].Select(SegmentDoc));
        }

        int chainCount = links.Count - chainStart;
        if (chainCount <= 0)
        {
            return docs.Concat(head);
        }

        bool broken = false;
        List<Doc> chain = [];
        for (int index = chainStart; index < links.Count; index++)
        {
            MemberExpressionSyntax member = (MemberExpressionSyntax)links[index][0];
            int targetEnd = parsed.End(member.Target);
            int dotIndex = parsed.TokenIndexAtOrAfter(targetEnd);
            int dotStart = dotIndex < parsed.Tokens.Count ? parsed.Tokens[dotIndex].Span.Start.Offset : targetEnd;
            broken |= HasNewline(targetEnd, dotStart);
            chain.Add(docs.Concat(docs.SoftLine(), docs.Concat(links[index].Select(SegmentDoc))));
        }

        if (chainCount < 2 && !broken)
        {
            return docs.Concat(head.Concat(chain.Select(link => docs.Concat(link.Children.Skip(1)))));
        }

        return docs.Group(docs.Concat(docs.Concat(head), docs.Indent(docs.Concat(chain))), broken);
    }

    private Doc SegmentDoc(ExpressionSyntax segment)
    {
        switch (segment)
        {
            case MemberExpressionSyntax member:
                return docs.Text((member.IsOptional ? "?." : ".") + member.Name);
            case CallExpressionSyntax call:
                (int open, int close) = CallBrackets(call, call.Callee);
                return docs.Concat(docs.Text(call.IsOptional ? "?." : string.Empty), ArgumentsDoc(call.Arguments, open, close));
            case IndexExpressionSyntax index:
                return docs.Concat(docs.Text(index.IsOptional ? "?[" : "["), Expr(index.Index), docs.Text("]"));
            default:
                SliceExpressionSyntax slice = (SliceExpressionSyntax)segment;
                return docs.Concat(docs.Text(slice.IsOptional ? "?[" : "["), RangeDoc(slice.Range), docs.Text("]"));
        }
    }
}
