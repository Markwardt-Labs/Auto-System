namespace Markwardt.ControlScript.Tests;

/// <summary>
/// A deterministic text measurer: every character is half the font size wide, and the ascent and descent are 0.8 and 0.2 of the size.
/// </summary>
internal sealed class FakeTextMeasurer : ITextMeasurer
{
    /// <inheritdoc />
    public double MeasureWidth(string text, SceneTextStyle style)
        => text.Length * ((style.Size * 0.5) + style.LetterSpacing);

    /// <inheritdoc />
    public SceneFontMetrics GetMetrics(SceneTextStyle style)
        => new(style.Size * 0.8, style.Size * 0.2);
}
