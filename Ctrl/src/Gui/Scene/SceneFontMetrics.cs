namespace Markwardt.ControlScript;

/// <summary>
/// The vertical metrics of a font at a size.
/// </summary>
/// <param name="Ascent">The distance from the baseline up to the top of the font box (positive).</param>
/// <param name="Descent">The distance from the baseline down to the bottom of the font box (positive).</param>
internal readonly record struct SceneFontMetrics(double Ascent, double Descent)
{
    /// <summary>
    /// Gets the height of the font box.
    /// </summary>
    public double Height => Ascent + Descent;
}
