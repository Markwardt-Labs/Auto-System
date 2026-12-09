namespace Markwardt.ControlScript;

/// <summary>
/// Draws laid-out lines of text with alignment, decoration, letter spacing and glyph fallback.
/// </summary>
internal interface ITextPainter
{
    /// <summary>
    /// Draws lines of text from the top of a box.
    /// </summary>
    /// <param name="canvas">The canvas.</param>
    /// <param name="lines">The laid-out lines.</param>
    /// <param name="style">The font settings.</param>
    /// <param name="color">The text color.</param>
    /// <param name="decoration">The decoration.</param>
    /// <param name="alignment">The horizontal alignment inside the box.</param>
    /// <param name="box">The box the lines are placed in.</param>
    /// <param name="centerVertically">Whether the block of lines is centered vertically in the box instead of starting at its top.</param>
    void Draw(SKCanvas canvas, IReadOnlyList<SceneTextLine> lines, SceneTextStyle style, SceneColor color, SceneTextDecoration decoration, SceneTextAlignment alignment, SceneRect box, bool centerVertically = false);
}

/// <inheritdoc />
internal sealed class TextPainter(IFontProvider fonts, ITextMeasurer measurer) : ITextPainter
{
    /// <inheritdoc />
    public void Draw(SKCanvas canvas, IReadOnlyList<SceneTextLine> lines, SceneTextStyle style, SceneColor color, SceneTextDecoration decoration, SceneTextAlignment alignment, SceneRect box, bool centerVertically = false)
    {
        double lineHeight = style.LineHeightPixels;
        SceneFontMetrics metrics = measurer.GetMetrics(style);
        double top = centerVertically ? box.Y + ((box.Height - (lines.Count * lineHeight)) / 2) : box.Y;
        using SKPaint paint = new() { IsAntialias = true, Color = color.ToSkia() };
        for (int index = 0; index < lines.Count; index++)
        {
            SceneTextLine line = lines[index];
            double x = alignment switch
            {
                SceneTextAlignment.Center => box.X + ((box.Width - line.Width) / 2),
                SceneTextAlignment.Right => box.Right - line.Width,
                _ => box.X,
            };

            double baseline = top + (index * lineHeight) + ((lineHeight - metrics.Height) / 2) + metrics.Ascent;
            DrawRuns(canvas, line.Text, style, paint, x, baseline);
            DrawDecoration(canvas, decoration, style, paint, x, baseline, line.Width);
        }
    }

    private void DrawRuns(SKCanvas canvas, string text, SceneTextStyle style, SKPaint paint, double x, double baseline)
    {
        double position = x;
        foreach (FontRun run in fonts.Split(text, style))
        {
            if (style.LetterSpacing == 0)
            {
                canvas.DrawText(run.Text, (float)position, (float)baseline, run.Font, paint);
            }
            else
            {
                System.Globalization.TextElementEnumerator elements = System.Globalization.StringInfo.GetTextElementEnumerator(run.Text);
                double cursor = position;
                while (elements.MoveNext())
                {
                    string element = (string)elements.Current;
                    canvas.DrawText(element, (float)cursor, (float)baseline, run.Font, paint);
                    cursor += run.Font.MeasureText(element) + style.LetterSpacing;
                }
            }

            position += run.Width;
        }
    }

    private void DrawDecoration(SKCanvas canvas, SceneTextDecoration decoration, SceneTextStyle style, SKPaint paint, double x, double baseline, double width)
    {
        if (decoration == SceneTextDecoration.None || width <= 0)
        {
            return;
        }

        float thickness = (float)Math.Max(1, style.Size / 14);
        float y = decoration == SceneTextDecoration.Underline ? (float)(baseline + (style.Size * 0.12)) : (float)(baseline - (style.Size * 0.3));
        using SKPaint line = new() { IsAntialias = true, Color = paint.Color, StrokeWidth = thickness, Style = SKPaintStyle.Stroke };
        canvas.DrawLine((float)x, y, (float)(x + width), y, line);
    }
}
