namespace Markwardt.ControlScript;

/// <summary>
/// A length: automatic, pixels, or a percent (0 to 100) of the parent's size.
/// </summary>
/// <param name="Kind">How the length is expressed.</param>
/// <param name="Value">The pixel or percent amount.</param>
internal readonly record struct SceneLength(SceneLengthKind Kind, double Value)
{
    /// <summary>
    /// Converts a pixel count to a length.
    /// </summary>
    /// <param name="pixels">The pixel count.</param>
    /// <returns>The length.</returns>
    public static implicit operator SceneLength(double pixels)
        => new(SceneLengthKind.Pixels, pixels);

    /// <summary>
    /// Creates a percent length.
    /// </summary>
    /// <param name="percent">The percent from 0 to 100.</param>
    /// <returns>The length.</returns>
    public static SceneLength OfPercent(double percent)
        => new(SceneLengthKind.Percent, percent);

    /// <summary>
    /// Gets a value indicating whether the length is automatic.
    /// </summary>
    public bool IsAutomatic => Kind == SceneLengthKind.Automatic;

    /// <summary>
    /// Resolves the length to pixels.
    /// </summary>
    /// <param name="basis">The size a percent refers to, or null when it is indefinite.</param>
    /// <returns>The pixels, or null for an automatic length or a percent of an indefinite basis.</returns>
    public double? Resolve(double? basis)
        => Kind switch
        {
            SceneLengthKind.Pixels => Value,
            SceneLengthKind.Percent when basis is not null => basis.Value * Value / 100,
            _ => null,
        };

    /// <inheritdoc />
    public override string ToString()
        => Kind switch
        {
            SceneLengthKind.Pixels => Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            SceneLengthKind.Percent => Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%",
            _ => "auto",
        };
}
