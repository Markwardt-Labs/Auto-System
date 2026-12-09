namespace Markwardt.ControlScript;

/// <summary>
/// An 8-bit RGBA color.
/// </summary>
/// <param name="red">The red component, 0 to 255.</param>
/// <param name="green">The green component, 0 to 255.</param>
/// <param name="blue">The blue component, 0 to 255.</param>
/// <param name="alpha">The alpha component, 0 (transparent) to 255 (opaque).</param>
internal sealed class ColorValue(byte red, byte green, byte blue, byte alpha = 255) : ScriptValue
{
    /// <summary>
    /// Parses <c>#rgb</c>, <c>#rgba</c>, <c>#rrggbb</c> or <c>#rrggbbaa</c>.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="color">The parsed color.</param>
    /// <returns>Whether the text is a color.</returns>
    public static bool TryParse(string text, [NotNullWhen(true)] out ColorValue? color)
    {
        color = null;
        if (text.Length < 4 || text[0] != '#' || !text.Skip(1).All(Uri.IsHexDigit))
        {
            return false;
        }

        string digits = text[1..];
        if (digits.Length is 3 or 4)
        {
            digits = string.Concat(digits.Select(character => new string(character, 2)));
        }

        if (digits.Length is not (6 or 8))
        {
            return false;
        }

        byte Part(int index)
            => byte.Parse(digits.AsSpan(index * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        color = new ColorValue(Part(0), Part(1), Part(2), digits.Length == 8 ? Part(3) : (byte)255);
        return true;
    }

    /// <summary>
    /// Creates a color from hue, saturation and lightness.
    /// </summary>
    /// <param name="hue">The hue in degrees.</param>
    /// <param name="saturation">The saturation from 0 to 1.</param>
    /// <param name="lightness">The lightness from 0 to 1.</param>
    /// <param name="alpha">The alpha from 0 to 1.</param>
    /// <returns>The color.</returns>
    public static ColorValue FromHsl(double hue, double saturation, double lightness, double alpha = 1)
    {
        double normalizedHue = ((hue % 360) + 360) % 360;
        double s = Math.Clamp(saturation, 0, 1);
        double l = Math.Clamp(lightness, 0, 1);
        double chroma = (1 - Math.Abs((2 * l) - 1)) * s;
        double x = chroma * (1 - Math.Abs((normalizedHue / 60 % 2) - 1));
        double m = l - (chroma / 2);
        (double r, double g, double b) = (int)(normalizedHue / 60) switch
        {
            0 => (chroma, x, 0.0),
            1 => (x, chroma, 0.0),
            2 => (0.0, chroma, x),
            3 => (0.0, x, chroma),
            4 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };

        return new ColorValue(ToByte((r + m) * 255), ToByte((g + m) * 255), ToByte((b + m) * 255), ToByte(alpha * 255));
    }

    /// <summary>
    /// Rounds and clamps a number to a byte.
    /// </summary>
    /// <param name="value">The number.</param>
    /// <returns>The byte.</returns>
    public static byte ToByte(double value)
        => (byte)Math.Clamp(Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);

    /// <summary>
    /// Gets the red component.
    /// </summary>
    public byte Red { get; } = red;

    /// <summary>
    /// Gets the green component.
    /// </summary>
    public byte Green { get; } = green;

    /// <summary>
    /// Gets the blue component.
    /// </summary>
    public byte Blue { get; } = blue;

    /// <summary>
    /// Gets the alpha component from 0 to 255.
    /// </summary>
    public byte Alpha { get; } = alpha;

    /// <inheritdoc />
    public override string TypeName => "Color";

    /// <summary>
    /// Gets hue (degrees), saturation and lightness (0 to 1).
    /// </summary>
    /// <returns>The components.</returns>
    public (double Hue, double Saturation, double Lightness) ToHsl()
    {
        double r = Red / 255.0;
        double g = Green / 255.0;
        double b = Blue / 255.0;
        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double lightness = (max + min) / 2;
        double delta = max - min;
        if (delta == 0)
        {
            return (0, 0, lightness);
        }

        double saturation = delta / (1 - Math.Abs((2 * lightness) - 1));
        double hue = max == r ? ((g - b) / delta % 6) : max == g ? (((b - r) / delta) + 2) : (((r - g) / delta) + 4);
        return ((hue * 60 + 360) % 360, saturation, lightness);
    }

    /// <summary>
    /// Formats as <c>#rrggbb</c>, or <c>#rrggbbaa</c> when not opaque.
    /// </summary>
    /// <returns>The hexadecimal text.</returns>
    public string ToHexadecimal()
        => Alpha == 255 ? $"#{Red:x2}{Green:x2}{Blue:x2}" : ToHexadecimalWithAlpha();

    /// <summary>
    /// Formats always as <c>#rrggbbaa</c>.
    /// </summary>
    /// <returns>The hexadecimal text.</returns>
    public string ToHexadecimalWithAlpha()
        => $"#{Red:x2}{Green:x2}{Blue:x2}{Alpha:x2}";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is ColorValue color && color.Red == Red && color.Green == Green && color.Blue == Blue && color.Alpha == Alpha;

    /// <inheritdoc />
    public override int ValueHash()
        => HashCode.Combine(Red, Green, Blue, Alpha);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(ToHexadecimal());
}
