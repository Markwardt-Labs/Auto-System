namespace Markwardt.ControlScript;

/// <summary>
/// The font settings needed to measure and draw text.
/// </summary>
internal sealed record SceneTextStyle
{
    /// <summary>
    /// Gets the family names tried in order.
    /// </summary>
    public IReadOnlyList<string> Families { get; init; } = ["sans-serif"];

    /// <summary>
    /// Gets the font size in logical pixels.
    /// </summary>
    public double Size { get; init; } = 14;

    /// <summary>
    /// Gets the weight from 100 to 900.
    /// </summary>
    public int Weight { get; init; } = 400;

    /// <summary>
    /// Gets a value indicating whether the font is italic.
    /// </summary>
    public bool Italic { get; init; }

    /// <summary>
    /// Gets the extra space after each character.
    /// </summary>
    public double LetterSpacing { get; init; }

    /// <summary>
    /// Gets the line height as a multiple of the font size.
    /// </summary>
    public double LineHeight { get; init; } = 1.25;

    /// <summary>
    /// Gets the height of one line in logical pixels.
    /// </summary>
    public double LineHeightPixels => Size * LineHeight;
}
