namespace Markwardt.ControlScript;

/// <summary>
/// Measures single lines of text. The layout engine depends only on this abstraction, so layout can be tested with a deterministic fake.
/// </summary>
internal interface ITextMeasurer
{
    /// <summary>
    /// Measures the width of one line of text (no line breaks), including letter spacing.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="style">The font settings.</param>
    /// <returns>The width in logical pixels.</returns>
    double MeasureWidth(string text, SceneTextStyle style);

    /// <summary>
    /// Gets the vertical font metrics at the style's size.
    /// </summary>
    /// <param name="style">The font settings.</param>
    /// <returns>The ascent and descent.</returns>
    SceneFontMetrics GetMetrics(SceneTextStyle style);
}

/// <inheritdoc />
internal sealed class TextMeasurer(IFontProvider fonts) : ITextMeasurer
{
    /// <inheritdoc />
    public double MeasureWidth(string text, SceneTextStyle style)
        => fonts.Split(text, style).Sum(run => run.Width);

    /// <inheritdoc />
    public SceneFontMetrics GetMetrics(SceneTextStyle style)
    {
        SKFontMetrics metrics = fonts.GetFont(style, fonts.GetTypeface(style)).Metrics;
        return new SceneFontMetrics(-metrics.Ascent, metrics.Descent);
    }
}
