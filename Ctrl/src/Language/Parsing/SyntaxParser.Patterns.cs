namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private PatternSyntax ParsePatternAlternatives()
    {
        SyntaxToken start = Current;
        PatternSyntax first = ParsePattern(true);

        if (!IsOperator("|"))
        {
            return first;
        }

        List<PatternSyntax> alternatives = [first];

        while (IsOperator("|"))
        {
            Advance();
            alternatives.Add(ParsePattern(true));
        }

        return new AlternativesPatternSyntax { Span = SpanFrom(start), Alternatives = alternatives };
    }

    private PatternSyntax ParsePattern(bool top)
    {
        SyntaxToken current = Current;

        switch (current.Kind)
        {
            case SyntaxTokenKind.Name:
                return ParseNamePattern(current);
            case SyntaxTokenKind.Operator when current.Text == "==":
                Advance();
                return new EqualityPatternSyntax { Value = ParseHeaderExpression(), Span = SpanFrom(current) };
            case SyntaxTokenKind.Operator when current.Text == "[":
                return ParseListPattern(current);
            case SyntaxTokenKind.Operator when current.Text is "-" or ".." or "..=":
            case SyntaxTokenKind.Integer or SyntaxTokenKind.Float:
                return ParseNumericPattern(current);
            case SyntaxTokenKind.String or SyntaxTokenKind.RawString or SyntaxTokenKind.Color or SyntaxTokenKind.Duration
                or SyntaxTokenKind.Percent or SyntaxTokenKind.Command:
                return new LiteralPatternSyntax { Value = ParseLiteral(), Span = SpanFrom(current) };
        }

        throw Fail($"expected a pattern but found {Describe(current)}");
    }

    private PatternSyntax ParseNamePattern(SyntaxToken current)
    {
        if (current.Text == "_")
        {
            Advance();
            return new WildcardPatternSyntax { Span = current.Span };
        }

        if (current.Text == "is")
        {
            Advance();
            return new TypePatternSyntax { Type = ParseType(), Span = SpanFrom(current) };
        }

        if (current.Text is "null" or "true" or "false")
        {
            return new LiteralPatternSyntax { Value = ParseLiteral(), Span = current.Span };
        }

        if (keywords.IsReserved(current.Text))
        {
            throw Fail($"unexpected {Describe(current)} in a pattern");
        }

        SyntaxToken next = Peek();

        if (IsOperator(next, "(") && !next.HasSpaceBefore)
        {
            Advance();
            return ParseRecordPattern(current);
        }

        Advance();

        if (!IsOperator("."))
        {
            return new BindingPatternSyntax { Name = current.Text, Span = current.Span };
        }

        string path = current.Text;

        while (IsOperator("."))
        {
            Advance();
            SyntaxToken member = Advance();

            if (member.Kind != SyntaxTokenKind.Name)
            {
                throw Fail("expected a name after '.' in a pattern", member);
            }

            path += "." + member.Text;
        }

        return new MemberPatternSyntax { Path = path, Span = SpanFrom(current) };
    }

    private PatternSyntax ParseListPattern(SyntaxToken open)
    {
        Advance();
        ParserContext saved = Enter(0);
        List<PatternSyntax> items = [];

        while (!IsOperator("]"))
        {
            if (IsOperator("..."))
            {
                SyntaxToken dots = Advance();
                SyntaxToken name = ExpectName("a rest binding name");
                items.Add(new RestPatternSyntax { Name = name.Text, Span = SpanFrom(dots) });
            }
            else
            {
                items.Add(ParsePattern(false));
            }

            if (IsOperator(",") || Current.Kind == SyntaxTokenKind.NewLine)
            {
                Advance();

                if (IsOperator("]"))
                {
                    throw Fail("trailing separator in list pattern");
                }

                continue;
            }

            break;
        }

        ExpectOperator("]");
        Leave(saved);
        return new ListPatternSyntax { Span = SpanFrom(open), Items = items };
    }

    private PatternSyntax ParseNumericPattern(SyntaxToken start)
    {
        if (start.Text is ".." or "..=" && start.Kind == SyntaxTokenKind.Operator)
        {
            Advance();

            if (!(Current.Kind is SyntaxTokenKind.Integer or SyntaxTokenKind.Float || IsOperator("-")))
            {
                throw Fail($"expected a number after '{start.Text}' in a range pattern but found {Describe(Current)}");
            }

            LiteralSyntax end = ParsePatternNumber($"a number after '{start.Text}' in a range pattern");
            return new RangePatternSyntax { Span = SpanFrom(start), End = end, IsInclusive = start.Text == "..=" };
        }

        LiteralSyntax low = ParsePatternNumber("a number after '-' in a pattern");

        if (!(IsOperator("..") || IsOperator("..=")))
        {
            return new LiteralPatternSyntax { Value = low, Span = low.Span };
        }

        SyntaxToken op = Advance();
        LiteralSyntax? high = null;

        if (Current.Kind is SyntaxTokenKind.Integer or SyntaxTokenKind.Float || IsOperator("-"))
        {
            high = ParsePatternNumber($"a number after '{op.Text}' in a range pattern");
        }

        return new RangePatternSyntax { Span = SpanFrom(start), Start = low, End = high, IsInclusive = op.Text == "..=" };
    }

    private LiteralSyntax ParsePatternNumber(string description)
    {
        SyntaxToken start = Current;
        bool negative = false;

        if (IsOperator("-"))
        {
            Advance();
            negative = true;
        }

        if (Current.Kind is not (SyntaxTokenKind.Integer or SyntaxTokenKind.Float))
        {
            throw Fail($"expected {description}");
        }

        return ParseNumber(start, negative);
    }

    private PatternSyntax ParseRecordPattern(SyntaxToken name)
    {
        bool isMap = name.Text == "Map";
        ExpectOperator("(");
        ParserContext saved = Enter(0);
        List<PatternEntrySyntax> entries = [];

        while (!IsOperator(")"))
        {
            entries.Add(ParsePatternEntry(isMap));

            if (IsOperator(",") || Current.Kind == SyntaxTokenKind.NewLine)
            {
                Advance();

                if (IsOperator(")"))
                {
                    throw Fail("trailing separator in pattern");
                }

                continue;
            }

            break;
        }

        ExpectOperator(")");
        Leave(saved);
        return isMap
            ? new MapPatternSyntax { Span = SpanFrom(name), Entries = entries }
            : new RecordPatternSyntax { Span = SpanFrom(name), TypeName = name.Text, Entries = entries };
    }

    private PatternEntrySyntax ParsePatternEntry(bool isMap)
    {
        if (IsOperator("..."))
        {
            SyntaxToken dots = Advance();
            SyntaxToken rest = ExpectName("a rest binding name");
            return new() { Span = SpanFrom(dots), Name = rest.Text, IsRest = true };
        }

        SyntaxToken key = Current.Kind == SyntaxTokenKind.Name && IsOperator(Peek(), ":") ? Advance() : ExpectName("a key or field name");
        PatternSyntax? pattern = null;

        if (IsOperator(":"))
        {
            Advance();
            pattern = ParsePattern(false);
        }
        else if (!isMap)
        {
            throw Fail($"a record pattern needs the field and what it binds ({key.Text}: binding), a bare name is only allowed in a Map pattern", key);
        }

        return new() { Span = SpanFrom(key), Name = key.Text, Pattern = pattern };
    }
}
