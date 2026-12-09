namespace Markwardt.ControlScript;

/// <summary>
/// Rewrites source text to the canonical form of the language: two-space indentation, one construct per line, inline bodies where they fit, and a soft limit of 100 columns that applies where a line can be wrapped.
/// </summary>
internal interface IFormatter
{
    /// <summary>
    /// Formats a source text. A text with syntax errors is returned unchanged with its diagnostics, because indentation carries the structure and nothing can be repaired safely.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <returns>The result.</returns>
    FormatResult Format(SourceText source);

    /// <summary>
    /// Formats a text.
    /// </summary>
    /// <param name="path">The path used in diagnostics.</param>
    /// <param name="text">The text.</param>
    /// <returns>The result.</returns>
    FormatResult Format(string path, string text);
}

/// <inheritdoc />
internal sealed class Formatter(ISourceReader reader, ISyntaxComparer comparer, IDocBuilder docs, IDocPrinter printer) : IFormatter
{
    /// <inheritdoc />
    public FormatResult Format(string path, string text)
        => Format(new SourceText(path, text));

    /// <inheritdoc />
    public FormatResult Format(SourceText source)
    {
        string original = source.Text;
        bool crlf = original.Contains("\r\n", StringComparison.Ordinal);
        string normalized = original.TrimStart('﻿').Replace("\r\n", "\n", StringComparison.Ordinal);
        ParsedSource parsed = reader.Read(new SourceText(source.Path, normalized));
        if (parsed.HasErrors || parsed.Tree is null)
        {
            return new() { Text = original, Changed = false, Succeeded = false, Diagnostics = parsed.Diagnostics };
        }

        string formatted = new FormatSession(parsed, docs, printer).Run();
        ParsedSource check = reader.Read(new SourceText(source.Path, formatted));
        bool sameMeaning = !check.HasErrors && check.Tree is not null && comparer.AreEqual(parsed.Tree, check.Tree);
        bool sameComments = parsed.Comments.Select(comment => comment.Text.Trim()).Order().SequenceEqual(check.Comments.Select(comment => comment.Text.Trim()).Order());
        if (!sameMeaning || !sameComments)
        {
            Diagnostic problem = new()
            {
                Code = "E0100",
                Message = "the formatter could not reproduce this file safely, so it was left unchanged",
                Span = source.GetSpan(0, 0),
            };
            return new() { Text = original, Changed = false, Succeeded = false, Diagnostics = [problem] };
        }

        string output = crlf ? formatted.Replace("\n", "\r\n", StringComparison.Ordinal) : formatted;
        return new() { Text = output, Changed = output != original, Succeeded = true, Diagnostics = [] };
    }
}
