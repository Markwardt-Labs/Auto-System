namespace Markwardt.ControlScript;

/// <summary>
/// Breaks text into lines for a given width using an <see cref="ITextMeasurer" />.
/// </summary>
internal interface ITextLayouter
{
    /// <summary>
    /// Gets the measurer the layouter uses.
    /// </summary>
    ITextMeasurer Measurer { get; }

    /// <summary>
    /// Lays out text into lines.
    /// </summary>
    /// <param name="text">The text; <c>\n</c> starts a new line.</param>
    /// <param name="style">The font settings.</param>
    /// <param name="maximumWidth">The width lines wrap at, or null for no limit.</param>
    /// <param name="wrap">Whether lines wrap at word boundaries; otherwise only explicit breaks split lines.</param>
    /// <param name="maximumLines">The most lines to keep, or null for all.</param>
    /// <param name="ellipsis">Whether a cut line ends in an ellipsis instead of overflowing.</param>
    /// <returns>The lines and total size.</returns>
    TextLayoutResult Layout(string text, SceneTextStyle style, double? maximumWidth, bool wrap = true, int? maximumLines = null, bool ellipsis = false);

    /// <summary>
    /// Measures the narrowest width the text can take, the width of its longest word.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The font settings.</param>
    /// <returns>The minimum content width.</returns>
    double MeasureMinimumWidth(string text, SceneTextStyle style);
}

/// <inheritdoc />
internal sealed class TextLayouter(ITextMeasurer measurer) : ITextLayouter
{
    /// <inheritdoc />
    public ITextMeasurer Measurer { get; } = measurer;

    /// <inheritdoc />
    public TextLayoutResult Layout(string text, SceneTextStyle style, double? maximumWidth, bool wrap = true, int? maximumLines = null, bool ellipsis = false)
    {
        List<SceneTextLine> lines = [];
        double? limit = maximumWidth;
        foreach (string paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (text.Length == 0)
            {
                break;
            }

            if (!wrap || limit is null)
            {
                lines.Add(new SceneTextLine(paragraph, Measurer.MeasureWidth(paragraph, style)));
            }
            else
            {
                WrapParagraph(paragraph, style, limit.Value, lines);
            }
        }

        if (maximumLines is not null && lines.Count > maximumLines.Value)
        {
            lines.RemoveRange(maximumLines.Value, lines.Count - maximumLines.Value);
            if (ellipsis && lines.Count > 0)
            {
                lines[^1] = Truncate(lines[^1].Text + "…", style, limit ?? double.MaxValue, true);
            }
        }
        else if (ellipsis && limit is not null)
        {
            for (int index = 0; index < lines.Count; index++)
            {
                if (lines[index].Width > limit.Value)
                {
                    lines[index] = Truncate(lines[index].Text, style, limit.Value, false);
                }
            }
        }

        double lineHeight = style.LineHeightPixels;
        double width = lines.Count == 0 ? 0 : lines.Max(line => line.Width);
        return new TextLayoutResult(lines, new SceneSize(width, lines.Count * lineHeight), lineHeight);
    }

    /// <inheritdoc />
    public double MeasureMinimumWidth(string text, SceneTextStyle style)
        => text.Split([' ', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).Select(word => Measurer.MeasureWidth(word, style)).DefaultIfEmpty(0).Max();

    private void WrapParagraph(string paragraph, SceneTextStyle style, double limit, List<SceneTextLine> lines)
    {
        string[] words = paragraph.Split(' ');
        string current = string.Empty;
        double currentWidth = 0;
        foreach (string word in words)
        {
            string candidate = current.Length == 0 ? word : current + " " + word;
            double candidateWidth = Measurer.MeasureWidth(candidate, style);
            if (candidateWidth <= limit || current.Length == 0 && word.Length == 0)
            {
                current = candidate;
                currentWidth = candidateWidth;
                continue;
            }

            if (current.Length > 0)
            {
                lines.Add(new SceneTextLine(current, currentWidth));
                current = string.Empty;
            }

            string remaining = word;
            while (remaining.Length > 0 && Measurer.MeasureWidth(remaining, style) > limit && remaining.Length > 1)
            {
                int fit = 1;
                while (fit < remaining.Length && Measurer.MeasureWidth(remaining[..(fit + 1)], style) <= limit)
                {
                    fit++;
                }

                lines.Add(new SceneTextLine(remaining[..fit], Measurer.MeasureWidth(remaining[..fit], style)));
                remaining = remaining[fit..];
            }

            current = remaining;
            currentWidth = Measurer.MeasureWidth(remaining, style);
        }

        lines.Add(new SceneTextLine(current, currentWidth));
    }

    private SceneTextLine Truncate(string text, SceneTextStyle style, double limit, bool alreadyHasEllipsis)
    {
        string body = alreadyHasEllipsis ? text[..^1] : text;
        while (body.Length > 0 && Measurer.MeasureWidth(body + "…", style) > limit)
        {
            body = body[..^1];
        }

        string result = body + "…";
        return new SceneTextLine(result, Measurer.MeasureWidth(result, style));
    }
}
