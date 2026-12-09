namespace Markwardt.ControlScript;

/// <summary>
/// A color with 8-bit channels, independent of any drawing library.
/// </summary>
/// <param name="R">The red channel.</param>
/// <param name="G">The green channel.</param>
/// <param name="B">The blue channel.</param>
/// <param name="A">The alpha channel (255 is opaque).</param>
internal readonly record struct SceneColor(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>
    /// Gets a fully transparent color.
    /// </summary>
    public static SceneColor Transparent { get; } = new(0, 0, 0, 0);

    /// <summary>
    /// Gets opaque white.
    /// </summary>
    public static SceneColor White { get; } = new(255, 255, 255);

    /// <summary>
    /// Gets opaque black.
    /// </summary>
    public static SceneColor Black { get; } = new(0, 0, 0);

    /// <summary>
    /// Parses <c>#rgb</c>, <c>#rrggbb</c> or <c>#rrggbbaa</c>.
    /// </summary>
    /// <param name="text">The hexadecimal text, with or without the leading hash.</param>
    /// <returns>The color.</returns>
    /// <exception cref="FormatException">The text is not a valid hexadecimal color.</exception>
    public static SceneColor Parse(string text)
    {
        string digits = text.TrimStart('#');
        if (digits.Length is 3 or 4)
        {
            digits = string.Concat(digits.Select(character => new string(character, 2)));
        }

        if (digits.Length is not (6 or 8) || !digits.All(char.IsAsciiHexDigit))
        {
            throw new FormatException($"'{text}' is not a hexadecimal color.");
        }

        byte Channel(int index)
            => byte.Parse(digits.AsSpan(index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        return new SceneColor(Channel(0), Channel(1), Channel(2), digits.Length == 8 ? Channel(3) : (byte)255);
    }

    /// <summary>
    /// Creates a color from hue, saturation and lightness.
    /// </summary>
    /// <param name="hue">The hue in degrees.</param>
    /// <param name="saturation">The saturation from 0 to 1.</param>
    /// <param name="lightness">The lightness from 0 to 1.</param>
    /// <param name="alpha">The alpha from 0 to 1.</param>
    /// <returns>The color.</returns>
    public static SceneColor FromHsl(double hue, double saturation, double lightness, double alpha = 1)
    {
        double h = ((hue % 360) + 360) % 360;
        double chroma = (1 - Math.Abs((2 * lightness) - 1)) * saturation;
        double x = chroma * (1 - Math.Abs((h / 60 % 2) - 1));
        double m = lightness - (chroma / 2);
        (double r, double g, double b) = (int)(h / 60) switch
        {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };

        return new SceneColor(ToByte((r + m) * 255), ToByte((g + m) * 255), ToByte((b + m) * 255), ToByte(alpha * 255));
    }

    private static byte ToByte(double value)
        => (byte)Math.Clamp(Math.Round(value), 0, 255);

    /// <summary>
    /// Gets a value indicating whether the color is fully transparent.
    /// </summary>
    public bool IsTransparent => A == 0;

    /// <summary>
    /// Replaces the alpha channel.
    /// </summary>
    /// <param name="alpha">The alpha from 0 to 1.</param>
    /// <returns>The color with the new alpha.</returns>
    public SceneColor WithAlpha(double alpha)
        => this with { A = ToByte(alpha * 255) };

    /// <summary>
    /// Multiplies the alpha channel.
    /// </summary>
    /// <param name="factor">The factor from 0 to 1.</param>
    /// <returns>The faded color.</returns>
    public SceneColor Fade(double factor)
        => this with { A = ToByte(A * factor) };

    /// <summary>
    /// Raises the HSL lightness by an amount.
    /// </summary>
    /// <param name="amount">The amount from 0 to 1.</param>
    /// <returns>The lighter color.</returns>
    public SceneColor Lighten(double amount)
    {
        (double hue, double saturation, double lightness) = ToHsl();
        return FromHsl(hue, saturation, Math.Clamp(lightness + amount, 0, 1), A / 255.0);
    }

    /// <summary>
    /// Lowers the HSL lightness by an amount.
    /// </summary>
    /// <param name="amount">The amount from 0 to 1.</param>
    /// <returns>The darker color.</returns>
    public SceneColor Darken(double amount)
        => Lighten(-amount);

    /// <summary>
    /// Mixes this color with another one.
    /// </summary>
    /// <param name="other">The other color.</param>
    /// <param name="ratio">The share of the other color from 0 to 1.</param>
    /// <returns>The mixed color.</returns>
    public SceneColor Mix(SceneColor other, double ratio)
    {
        double t = Math.Clamp(ratio, 0, 1);
        byte Blend(byte from, byte to)
            => ToByte(from + ((to - from) * t));

        return new SceneColor(Blend(R, other.R), Blend(G, other.G), Blend(B, other.B), Blend(A, other.A));
    }

    /// <summary>
    /// Formats the color as <c>#rrggbb</c>, or <c>#rrggbbaa</c> when it is not opaque.
    /// </summary>
    /// <returns>The hexadecimal text.</returns>
    public string ToHexadecimal()
        => A == 255 ? $"#{R:x2}{G:x2}{B:x2}" : $"#{R:x2}{G:x2}{B:x2}{A:x2}";

    /// <inheritdoc />
    public override string ToString()
        => ToHexadecimal();

    private (double Hue, double Saturation, double Lightness) ToHsl()
    {
        double r = R / 255.0;
        double g = G / 255.0;
        double b = B / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double lightness = (max + min) / 2;
        double delta = max - min;
        if (delta == 0)
        {
            return (0, 0, lightness);
        }

        double saturation = delta / (1 - Math.Abs((2 * lightness) - 1));
        double hue = max == r ? 60 * (((g - b) / delta % 6 + 6) % 6) : max == g ? 60 * (((b - r) / delta) + 2) : 60 * (((r - g) / delta) + 4);
        return (hue, saturation, lightness);
    }
}
