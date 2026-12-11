namespace Markwardt.ControlScript;

/// <summary>
/// Splits a source text into raw tokens, without indentation tokens.
/// </summary>
internal interface ITokenScanner
{
    /// <summary>
    /// Scans the whole text.
    /// </summary>
    /// <param name="diagnostics">Receives the first lexical error, if any.</param>
    /// <returns>The tokens scanned before the first error, and the offset of that error if there was one.</returns>
    LexResult Scan(IDiagnosticCollector diagnostics);
}

/// <inheritdoc />
internal sealed class TokenScanner(SourceText source) : ITokenScanner
{
    private readonly string text = source.Text;

    private readonly string[] operators =
    [
        "**=", "??=", "<=>", "..=", "...",
        "**", "??", "?.", "?[", "|>", "||", "&&", "==", "!=", "<=", ">=", "+=", "-=", "*=", "/=", "%=", "=>", "->", "..",
        "+", "-", "*", "/", "%", "=", "<", ">", "!", "|", ".", ",", ":", "(", ")", "[", "]", "@", "?",
    ];

    private readonly HashSet<string> units =
    [
        "Millisecond", "Milliseconds", "Second", "Seconds", "Minute", "Minutes", "Hour", "Hours", "Day", "Days",
    ];

    private readonly List<string> documentation = [];
    private int index;
    private int lineStart;
    private int lineIndent;
    private bool lineHasTab;
    private int closingDelimiter;

    /// <inheritdoc />
    public LexResult Scan(IDiagnosticCollector diagnostics)
    {
        List<SyntaxToken> tokens = [];

        try
        {
            ScanAll(tokens);
            return new() { Tokens = tokens };
        }
        catch (SyntaxException exception)
        {
            diagnostics.Add(exception.Diagnostic);
            return new() { Tokens = tokens, FailedAt = exception.Diagnostic.Span.Start.Offset };
        }
    }

    private bool IsIdentifierStart(char value)
        => value is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or '_';

    private bool IsIdentifierPart(char value)
        => IsIdentifierStart(value) || IsDigit(value);

    private bool IsDigit(char value)
        => value is >= '0' and <= '9';

    private bool IsHexDigit(char value)
        => IsDigit(value) || value is (>= 'a' and <= 'f') or (>= 'A' and <= 'F');

    private char CharAt(int offset)
        => offset < text.Length ? text[offset] : '\0';

    private void ScanAll(List<SyntaxToken> tokens)
    {
        if (text.StartsWith('﻿'))
        {
            index = 1;
        }

        MeasureIndent();

        if (string.CompareOrdinal(text, index, "#!", 0, 2) == 0)
        {
            while (index < text.Length && text[index] != '\n')
            {
                index++;
            }
        }

        int depth = 0;
        Stack<SyntaxToken> open = [];
        int previousEndLine = 0;
        int previousEnd = -1;

        while (true)
        {
            SkipTrivia(false);

            if (index >= text.Length)
            {
                break;
            }

            int indent = lineIndent;
            bool hasTab = lineHasTab;
            int currentLineStart = lineStart;
            SyntaxToken token = ScanToken();
            bool first = token.Span.Line > previousEndLine;
            token = token with
            {
                HasSpaceBefore = token.Span.Start.Offset != previousEnd,
                IsFirstOnLine = first,
                BracketDepth = depth,
                Documentation = TakeDocumentation(),
            };

            if (first)
            {
                token = token with { LineIndent = indent };

                if (hasTab)
                {
                    throw TabError(currentLineStart);
                }
            }

            if (token.Kind == SyntaxTokenKind.Operator)
            {
                depth = TrackBrackets(token, open, depth);
            }

            previousEndLine = token.Span.EndLine;
            previousEnd = index;
            tokens.Add(token);
        }

        if (open.Count > 0)
        {
            throw UnclosedError(tokens, open.Peek());
        }
    }

    private SyntaxException UnclosedError(List<SyntaxToken> tokens, SyntaxToken opener)
    {
        SyntaxException error = Error(Diagnostic.UnmatchedBracket, $"unclosed '{opener.Text}'", opener.Span.Start.Offset, opener.Span.End.Offset);
        int index = tokens.FindIndex(token => token.Span.Start.Offset == opener.Span.Start.Offset);
        return index > 0 && !opener.HasSpaceBefore && tokens[index - 1].IsName("Function")
            ? new(error.Diagnostic with { Hint = "close the parameter types of the function type, as in Function(Item) -> Condition" })
            : error;
    }

    private int TrackBrackets(SyntaxToken token, Stack<SyntaxToken> open, int depth)
    {
        switch (token.Text)
        {
            case "(" or "[" or "?[":
                open.Push(token);
                return depth + 1;
            case ")" or "]":
                if (open.Count == 0)
                {
                    throw Error(Diagnostic.UnmatchedBracket, $"unmatched '{token.Text}'", token.Span.Start.Offset, token.Span.End.Offset);
                }

                SyntaxToken opener = open.Pop();

                if ((token.Text == ")" && opener.Text != "(") || (token.Text == "]" && opener.Text == "("))
                {
                    throw Error(
                        Diagnostic.UnmatchedBracket,
                        $"'{token.Text}' does not match '{opener.Text}' opened at {opener.Span.Line}:{opener.Span.Column}",
                        token.Span.Start.Offset,
                        token.Span.End.Offset);
                }

                return depth - 1;
            default:
                return depth;
        }
    }

    private SyntaxException TabError(int start)
    {
        int end = start;

        while (end < text.Length && text[end] is ' ' or '\t')
        {
            end++;
        }

        string replacement = text[start..end].Replace("\t", "  ");
        SourceSpan span = source.GetSpan(start, end);
        return new(new()
        {
            Code = Diagnostic.TabIndentation,
            Message = "a tab in indentation is not allowed (spaces only)",
            Span = span,
            Hint = "indent with spaces; the formatter uses two",
            Fixes = [new() { Description = "replace the tabs with spaces", Edits = [new() { Span = span, NewText = replacement }] }],
        });
    }

    private SyntaxException Error(string code, string message, int start, int? end = null)
    {
        int clampedStart = Math.Min(start, text.Length);
        int clampedEnd = Math.Min(Math.Max(end ?? start + 1, clampedStart + 1), text.Length);
        return new(new() { Code = code, Message = message, Span = source.GetSpan(clampedStart, Math.Max(clampedEnd, clampedStart)) });
    }

    private string? TakeDocumentation()
    {
        if (documentation.Count == 0)
        {
            return null;
        }

        string joined = string.Join('\n', documentation);
        documentation.Clear();
        return joined;
    }

    private void MeasureIndent()
    {
        lineStart = index;
        int count = 0;
        bool tab = false;

        while (index + count < text.Length && text[index + count] is ' ' or '\t')
        {
            if (text[index + count] == '\t')
            {
                tab = true;
            }

            count++;
        }

        lineIndent = count;
        lineHasTab = tab;
    }

    private void SkipTrivia(bool interpolation)
    {
        while (index < text.Length)
        {
            char current = text[index];

            if (current is ' ' or '\t')
            {
                index++;
            }
            else if (current == '\r')
            {
                if (CharAt(index + 1) != '\n')
                {
                    throw Error(Diagnostic.InvalidLiteral, "bare carriage return (only LF or CRLF line endings are allowed)", index, index + 1);
                }

                index++;
            }
            else if (current == '\n')
            {
                if (interpolation)
                {
                    throw Error(Diagnostic.InvalidLiteral, "a newline inside a string interpolation is not allowed", index, index + 1);
                }

                index++;
                MeasureIndent();
            }
            else if (current == '/' && CharAt(index + 1) is '/' or '*' && interpolation)
            {
                throw Error(Diagnostic.InvalidLiteral, "a comment inside a string interpolation is not allowed", index, index + 2);
            }
            else if (current == '/' && CharAt(index + 1) == '/')
            {
                SkipLineComment();
            }
            else if (current == '/' && CharAt(index + 1) == '*')
            {
                SkipBlockComment();
            }
            else
            {
                break;
            }
        }
    }

    private void SkipLineComment()
    {
        int start = index;

        while (index < text.Length && text[index] != '\n')
        {
            index++;
        }

        if (CharAt(start + 2) == '/' && CharAt(start + 3) != '/')
        {
            string line = text[(start + 3)..index].TrimEnd('\r');
            documentation.Add(line.StartsWith(' ') ? line[1..] : line);
        }
    }

    private void SkipBlockComment()
    {
        int start = index;
        int depth = 0;

        while (true)
        {
            if (index >= text.Length)
            {
                throw Error(Diagnostic.InvalidLiteral, "unterminated block comment", start, start + 2);
            }

            if (text[index] == '/' && CharAt(index + 1) == '*')
            {
                depth++;
                index += 2;
            }
            else if (text[index] == '*' && CharAt(index + 1) == '/')
            {
                depth--;
                index += 2;

                if (depth == 0)
                {
                    return;
                }
            }
            else
            {
                index++;
            }
        }
    }

    private SyntaxToken Make(SyntaxTokenKind kind, int start, IReadOnlyList<StringTokenPart>? parts = null)
        => new()
        {
            Kind = kind,
            Text = text[start..index],
            Span = source.GetSpan(start, index),
            Parts = parts ?? [],
        };

    private SyntaxToken ScanToken()
    {
        int start = index;
        char current = text[index];

        if (IsIdentifierStart(current))
        {
            if (current == 'r' && CharAt(index + 1) == '"')
            {
                return ScanRawString(start);
            }

            while (index < text.Length && IsIdentifierPart(text[index]))
            {
                index++;
            }

            return Make(SyntaxTokenKind.Name, start);
        }

        if (IsDigit(current))
        {
            return ScanNumber(start);
        }

        if (current == '"')
        {
            return CharAt(index + 1) == '"' && CharAt(index + 2) == '"' ? ScanMultiline(start, false) : ScanQuoted(start, '"', SyntaxTokenKind.String);
        }

        if (current == '`')
        {
            return ScanQuoted(start, '`', SyntaxTokenKind.Command);
        }

        if (current == '#')
        {
            return ScanColor(start);
        }

        if (current is ';' or '{' or '}')
        {
            throw BraceError(current, start);
        }

        foreach (string candidate in operators)
        {
            if (string.CompareOrdinal(text, index, candidate, 0, candidate.Length) == 0)
            {
                index += candidate.Length;
                return Make(SyntaxTokenKind.Operator, start);
            }
        }

        int width = char.IsHighSurrogate(current) && index + 1 < text.Length ? 2 : 1;
        throw Error(Diagnostic.InvalidLiteral, $"unexpected character '{text.Substring(index, width)}'", start, start + width);
    }

    private SyntaxException BraceError(char current, int start)
    {
        SourceSpan span = source.GetSpan(start, start + 1);
        DiagnosticFix[] fixes = current == ';'
            ? [new() { Description = "remove the semicolon", Edits = [new() { Span = span, NewText = "" }] }]
            : [];
        return new(new()
        {
            Code = Diagnostic.BraceOrSemicolon,
            Message = $"'{current}' is not allowed here: no braces or semicolons outside string interpolation",
            Span = span,
            Hint = "blocks are made with indentation and a newline ends a statement",
            Fixes = fixes,
        });
    }

    private SyntaxToken ScanColor(int start)
    {
        index++;
        int digits = index;

        while (index < text.Length && IsHexDigit(text[index]))
        {
            index++;
        }

        int count = index - digits;

        if (count is 3 or 4 or 6 or 8 && !(index < text.Length && IsIdentifierPart(text[index])))
        {
            return Make(SyntaxTokenKind.Color, start);
        }

        throw Error(Diagnostic.InvalidLiteral, "invalid color literal (expected #rgb, #rgba, #rrggbb or #rrggbbaa)", start, index);
    }

    private SyntaxToken ScanNumber(int start)
    {
        SyntaxTokenKind kind = SyntaxTokenKind.Integer;

        if (text[index] == '0' && CharAt(index + 1) is 'x' or 'X')
        {
            index += 2;
            int digits = index;

            while (index < text.Length && (IsHexDigit(text[index]) || text[index] == '_'))
            {
                index++;
            }

            if (index == digits)
            {
                throw Error(Diagnostic.InvalidLiteral, "hex literal needs digits", start);
            }

            RejectSuffix(start);
            return Make(SyntaxTokenKind.Integer, start);
        }

        if (text[index] == '0' && CharAt(index + 1) is 'b' or 'B')
        {
            index += 2;
            int digits = index;

            while (index < text.Length && text[index] is '0' or '1' or '_')
            {
                index++;
            }

            if (index == digits)
            {
                throw Error(Diagnostic.InvalidLiteral, "binary literal needs digits", start);
            }

            RejectSuffix(start);
            return Make(SyntaxTokenKind.Integer, start);
        }

        SkipDigits();

        if (CharAt(index) == '.' && IsDigit(CharAt(index + 1)))
        {
            kind = SyntaxTokenKind.Float;
            index++;
            SkipDigits();
        }

        if (CharAt(index) is 'e' or 'E')
        {
            int exponent = index + 1;

            if (CharAt(exponent) is '+' or '-')
            {
                exponent++;
            }

            if (IsDigit(CharAt(exponent)))
            {
                kind = SyntaxTokenKind.Float;
                index = exponent;

                while (index < text.Length && IsDigit(text[index]))
                {
                    index++;
                }
            }
        }

        if (CharAt(index) == '%')
        {
            index++;
            return Make(SyntaxTokenKind.Percent, start);
        }

        if (index < text.Length && IsIdentifierStart(text[index]))
        {
            int word = index;

            while (index < text.Length && IsIdentifierPart(text[index]))
            {
                index++;
            }

            string unit = text[word..index];

            if (!units.Contains(unit))
            {
                throw Error(Diagnostic.InvalidLiteral, $"unknown duration unit '{unit}' after number (units: Millisecond(s), Second(s), Minute(s), Hour(s), Day(s))", start);
            }

            return Make(SyntaxTokenKind.Duration, start);
        }

        return Make(kind, start);
    }

    private void SkipDigits()
    {
        while (index < text.Length && (IsDigit(text[index]) || text[index] == '_'))
        {
            index++;
        }
    }

    private void RejectSuffix(int start)
    {
        if (index < text.Length && IsIdentifierPart(text[index]))
        {
            throw Error(Diagnostic.InvalidLiteral, "unexpected characters after numeric literal", start);
        }
    }

    private SyntaxToken ScanRawString(int start)
    {
        index++;

        if (CharAt(index) == '"' && CharAt(index + 1) == '"' && CharAt(index + 2) == '"')
        {
            return ScanMultiline(start, true);
        }

        index++;
        int begin = index;

        while (true)
        {
            if (index >= text.Length || text[index] is '\n' or '\r')
            {
                throw Error(Diagnostic.InvalidLiteral, "unterminated raw string (raw strings are single line and cannot contain a double quote)", start);
            }

            if (text[index] == '"')
            {
                break;
            }

            index++;
        }

        string content = text[begin..index];
        index++;
        return Make(SyntaxTokenKind.RawString, start, [new TextTokenPart { Text = content }]);
    }

    private SyntaxToken ScanQuoted(int start, char quote, SyntaxTokenKind kind)
    {
        index++;
        List<StringTokenPart> parts = [];
        StringBuilder builder = new();
        bool command = kind == SyntaxTokenKind.Command;

        while (true)
        {
            if (index >= text.Length || text[index] is '\n' or '\r')
            {
                throw Error(Diagnostic.InvalidLiteral, $"unterminated {(command ? "command literal" : "string")}", start);
            }

            char current = text[index];

            if (current == quote)
            {
                index++;
                break;
            }

            if (current == '\\')
            {
                ScanEscape(builder, command);
            }
            else if (current == '{')
            {
                Flush(parts, builder);
                parts.Add(ScanInterpolation(command));
            }
            else if (current == '}')
            {
                throw Error(Diagnostic.InvalidLiteral, "a literal '}' in a string must be written \\}", index, index + 1);
            }
            else
            {
                builder.Append(current);
                index++;
            }
        }

        Flush(parts, builder);
        return Make(kind, start, parts);
    }

    private SyntaxToken ScanMultiline(int start, bool raw)
    {
        index += 3;

        if (CharAt(index) == '\r' && CharAt(index + 1) == '\n')
        {
            index += 2;
        }
        else if (CharAt(index) == '\n')
        {
            index++;
        }
        else
        {
            throw Error(Diagnostic.InvalidLiteral, "the rest of the opening line after \"\"\" must be empty", start, index + 1);
        }

        int contentStart = index;
        ScanMultilineBody(raw, null, 0);
        int lineBegin = text.LastIndexOf('\n', closingDelimiter - 1) + 1;
        int width = 0;

        while (lineBegin + width < closingDelimiter && text[lineBegin + width] is ' ' or '\t')
        {
            width++;
        }

        if (lineBegin + width != closingDelimiter)
        {
            throw Error(Diagnostic.InvalidLiteral, "the closing \"\"\" must be the first non-blank text on its line", lineBegin, closingDelimiter + 3);
        }

        string indent = text.Substring(lineBegin, width);
        int contentEnd = lineBegin == contentStart ? contentStart : lineBegin - 1 - (lineBegin >= 2 && text[lineBegin - 2] == '\r' ? 1 : 0);
        index = contentStart;
        List<StringTokenPart> parts = ScanMultilineBody(raw, indent, contentEnd);
        index = closingDelimiter + 3;
        return Make(raw ? SyntaxTokenKind.RawString : SyntaxTokenKind.String, start, parts);
    }

    private List<StringTokenPart> ScanMultilineBody(bool raw, string? indent, int contentEnd)
    {
        List<StringTokenPart> parts = [];
        StringBuilder builder = new();
        bool atLineStart = indent is not null;
        int begin = index;

        while (true)
        {
            if (indent is null)
            {
                if (index >= text.Length)
                {
                    throw Error(Diagnostic.InvalidLiteral, "unterminated multi-line string", begin - 3);
                }

                if (string.CompareOrdinal(text, index, "\"\"\"", 0, 3) == 0)
                {
                    closingDelimiter = index;
                    break;
                }
            }
            else if (index >= contentEnd)
            {
                break;
            }

            if (atLineStart)
            {
                StripIndent(indent!);
                atLineStart = false;
                continue;
            }

            char current = text[index];

            if (current == '\r' && CharAt(index + 1) == '\n')
            {
                index++;
            }
            else if (current == '\n')
            {
                builder.Append('\n');
                index++;
                atLineStart = indent is not null;
            }
            else if (!raw && current == '\\')
            {
                ScanEscape(builder, false);
            }
            else if (!raw && current == '{')
            {
                Flush(parts, builder);
                parts.Add(ScanInterpolation(false));
            }
            else if (!raw && current == '}')
            {
                throw Error(Diagnostic.InvalidLiteral, "a literal '}' in a string must be written \\}", index, index + 1);
            }
            else
            {
                builder.Append(current);
                index++;
            }
        }

        Flush(parts, builder);
        return parts;
    }

    private void StripIndent(string indent)
    {
        int matched = 0;

        while (matched < indent.Length && CharAt(index + matched) == indent[matched])
        {
            matched++;
        }

        if (matched == indent.Length)
        {
            index += matched;
            return;
        }

        int rest = index + matched;

        while (rest < text.Length && text[rest] is ' ' or '\t')
        {
            rest++;
        }

        if (rest >= text.Length || text[rest] is '\n' or '\r')
        {
            index = rest;
            return;
        }

        throw Error(Diagnostic.InvalidLiteral, "a line of a multi-line string is indented less than the closing \"\"\" (its indentation is removed from every line)", index, rest + 1);
    }

    private void Flush(List<StringTokenPart> parts, StringBuilder builder)
    {
        if (builder.Length > 0)
        {
            parts.Add(new TextTokenPart { Text = builder.ToString() });
            builder.Clear();
        }
    }

    private void ScanEscape(StringBuilder builder, bool command)
    {
        int start = index;
        index++;

        if (index >= text.Length)
        {
            throw Error(Diagnostic.InvalidLiteral, "unterminated escape", start);
        }

        char escaped = text[index++];

        if (command)
        {
            if (escaped is '`' or '\\' or '{' or '}')
            {
                builder.Append(escaped);
                return;
            }

            throw Error(Diagnostic.InvalidLiteral, $"unknown escape '\\{escaped}' in a command literal (valid: \\` \\\\ \\{{ \\}})", start);
        }

        switch (escaped)
        {
            case 'n':
                builder.Append('\n');
                return;
            case 'r':
                builder.Append('\r');
                return;
            case 't':
                builder.Append('\t');
                return;
            case '0':
                builder.Append('\0');
                return;
            case '\\' or '"' or '{' or '}':
                builder.Append(escaped);
                return;
            case 'u':
                ScanUnicodeEscape(builder, start);
                return;
            default:
                throw Error(Diagnostic.InvalidLiteral, $"unknown escape '\\{escaped}' (valid: \\n \\r \\t \\0 \\\\ \\\" \\{{ \\}} \\u{{hex}})", start);
        }
    }

    private void ScanUnicodeEscape(StringBuilder builder, int start)
    {
        if (CharAt(index) == '{')
        {
            int end = index + 1;

            while (end < text.Length && IsHexDigit(text[end]))
            {
                end++;
            }

            if (end > index + 1 && CharAt(end) == '}' && int.TryParse(text.AsSpan(index + 1, end - index - 1), NumberStyles.AllowHexSpecifier, null, out int scalar) && Rune.IsValid(scalar))
            {
                builder.Append(char.ConvertFromUtf32(scalar));
                index = end + 1;
                return;
            }
        }

        throw Error(Diagnostic.InvalidLiteral, "invalid \\u{...} escape", start);
    }

    private InterpolationTokenPart ScanInterpolation(bool command)
    {
        int open = index;
        index++;
        bool raw = false;

        if (command && CharAt(index) == '!')
        {
            raw = true;
            index++;
        }

        List<SyntaxToken> tokens = [];
        int previousEnd = index;

        while (true)
        {
            SkipTrivia(true);

            if (index >= text.Length)
            {
                throw Error(Diagnostic.InvalidLiteral, "unterminated interpolation", open, open + 1);
            }

            if (text[index] == '}')
            {
                tokens.Add(new() { Kind = SyntaxTokenKind.EndOfFile, Text = "}", Span = source.GetSpan(index, index + 1) });
                index++;
                break;
            }

            SyntaxToken token = ScanToken();
            tokens.Add(token with { HasSpaceBefore = token.Span.Start.Offset != previousEnd });
            previousEnd = index;
        }

        return new() { Tokens = tokens, IsRaw = raw, Span = source.GetSpan(open, index) };
    }
}
