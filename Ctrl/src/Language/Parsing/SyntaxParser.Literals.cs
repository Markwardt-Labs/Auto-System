namespace Markwardt.ControlScript;

internal sealed partial class SyntaxParser
{
    private LiteralSyntax ParseLiteral()
    {
        SyntaxToken token = Current;

        switch (token.Kind)
        {
            case SyntaxTokenKind.Integer or SyntaxTokenKind.Float:
                return ParseNumber(token, false);
            case SyntaxTokenKind.Duration:
                Advance();
                return ParseDuration(token);
            case SyntaxTokenKind.Percent:
                Advance();
                return new PercentLiteralSyntax { Span = token.Span, Value = ParseDecimal(token, token.Text[..^1]) };
            case SyntaxTokenKind.Color:
                Advance();
                return ParseColor(token);
            case SyntaxTokenKind.String:
                Advance();
                return new StringLiteralSyntax { Span = token.Span, Parts = ParseParts(token) };
            case SyntaxTokenKind.RawString:
                Advance();
                return new StringLiteralSyntax { Span = token.Span, Parts = ParseParts(token), IsRaw = true };
            case SyntaxTokenKind.Command:
                Advance();
                return new CommandLiteralSyntax { Span = token.Span, Parts = ParseParts(token) };
            default:
                Advance();
                return token.Text switch
                {
                    "true" => new BooleanLiteralSyntax { Span = token.Span, Value = true },
                    "false" => new BooleanLiteralSyntax { Span = token.Span, Value = false },
                    _ => new NullLiteralSyntax { Span = token.Span },
                };
        }
    }

    private LiteralSyntax ParseNumber(SyntaxToken start, bool negative)
    {
        SyntaxToken number = Advance();
        SourceSpan span = start.Span.Through(number.Span);

        if (number.Kind == SyntaxTokenKind.Float)
        {
            double value = double.Parse(number.Text.Replace("_", ""), NumberStyles.Float, CultureInfo.InvariantCulture);
            return new FloatLiteralSyntax { Span = span, Value = negative ? -value : value };
        }

        return new IntegerLiteralSyntax { Span = span, Value = ParseInteger(number, negative) };
    }

    private long ParseInteger(SyntaxToken token, bool negative)
    {
        string digits = token.Text.Replace("_", "");
        ulong value = 0;
        bool ok;

        if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            ok = ulong.TryParse(digits[2..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }
        else if (digits.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
        {
            ok = digits.Length > 2 && digits.Length <= 66 && digits[2..].TrimStart('0').Length <= 64;

            if (ok)
            {
                value = digits[2..].Aggregate(0UL, (total, bit) => (total << 1) | (bit == '1' ? 1UL : 0UL));
            }
        }
        else
        {
            ok = ulong.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        ulong limit = negative ? (ulong)long.MaxValue + 1 : (ulong)long.MaxValue;

        if (!ok || value > limit)
        {
            throw Fail("integer literal is too large (integers are 64-bit signed)", token, Diagnostic.InvalidLiteral);
        }

        return negative ? unchecked((long)(0UL - value)) : (long)value;
    }

    private decimal ParseDecimal(SyntaxToken token, string digits)
        => decimal.TryParse(digits.Replace("_", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out decimal value)
            ? value
            : throw Fail("number is too large for a duration or percent", token, Diagnostic.InvalidLiteral);

    private DurationLiteralSyntax ParseDuration(SyntaxToken token)
    {
        int split = token.Text.Length;

        while (split > 0 && char.IsLetter(token.Text[split - 1]))
        {
            split--;
        }

        DurationUnit unit = token.Text[split..].TrimEnd('s') switch
        {
            "Millisecond" => DurationUnit.Milliseconds,
            "Second" => DurationUnit.Seconds,
            "Minute" => DurationUnit.Minutes,
            "Hour" => DurationUnit.Hours,
            _ => DurationUnit.Days,
        };
        return new() { Span = token.Span, Amount = ParseDecimal(token, token.Text[..split]), Unit = unit };
    }

    private ColorLiteralSyntax ParseColor(SyntaxToken token)
    {
        string hex = token.Text[1..];

        if (hex.Length is 3 or 4)
        {
            hex = string.Concat(hex.Select(digit => new string(digit, 2)));
        }

        byte Channel(int index)
            => byte.Parse(hex.AsSpan(index * 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);

        return new()
        {
            Span = token.Span,
            Red = Channel(0),
            Green = Channel(1),
            Blue = Channel(2),
            Alpha = hex.Length == 8 ? Channel(3) : (byte)255,
        };
    }

    private IReadOnlyList<StringPartSyntax> ParseParts(SyntaxToken token)
    {
        List<StringPartSyntax> parts = [];

        foreach (StringTokenPart part in token.Parts)
        {
            switch (part)
            {
                case TextTokenPart text:
                    parts.Add(new TextPartSyntax { Span = token.Span, Text = text.Text });
                    break;
                case InterpolationTokenPart interpolation:
                    ExpressionSyntax expression = ParseInterpolation(interpolation);
                    parts.Add(new InterpolationPartSyntax { Span = interpolation.Span, Expression = expression, IsRaw = interpolation.IsRaw });
                    break;
            }
        }

        return parts;
    }

    private ExpressionSyntax ParseInterpolation(InterpolationTokenPart part)
    {
        SyntaxParser inner = new(part.Tokens, source, keywords);
        ExpressionSyntax expression = inner.ParseExpression();

        if (inner.Current.Kind != SyntaxTokenKind.EndOfFile)
        {
            throw inner.Fail($"unexpected {Describe(inner.Current)} in string interpolation");
        }

        return expression;
    }
}
