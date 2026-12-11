namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Color</c> constructors and members.
/// </summary>
internal sealed class ColorLibrary : IBuiltinLibrary
{
    private readonly string type = "Color";

    private byte Component(BoundArguments arguments, int index)
    {
        double value = arguments.Number(index);
        return value is >= 0 and <= 255 ? ColorValue.ToByte(value) : throw ScriptException.ValueError($"The color component '{arguments.Function.Parameters[index].Name}' must be from 0 to 255 but is {value}");
    }

    private double Ratio(BoundArguments arguments, int index)
    {
        double value = arguments.Number(index);
        return value is >= 0 and <= 1 ? value : throw ScriptException.ValueError($"'{arguments.Function.Parameters[index].Name}' must be from 0 to 1 but is {value}");
    }

    private ColorValue Shift(ColorValue color, double amount)
    {
        (double hue, double saturation, double lightness) = color.ToHsl();
        return ColorValue.FromHsl(hue, saturation, lightness + amount, color.Alpha / 255.0);
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Function(type, "FromRgb(red, green, blue, alpha = 1)", "A color from components 0 to 255 and alpha 0 to 1.", arguments =>
            new ColorValue(Component(arguments, 0), Component(arguments, 1), Component(arguments, 2), ColorValue.ToByte(Ratio(arguments, 3) * 255)));
        registry.Function(type, "FromHsl(hue, saturation, lightness, alpha = 1)", "A color from a hue in degrees and saturation, lightness and alpha from 0 to 1.", arguments =>
            ColorValue.FromHsl(arguments.Number(0), Ratio(arguments, 1), Ratio(arguments, 2), Ratio(arguments, 3)));
        registry.Property(type, "Red", "The red component, 0 to 255.", value => new IntegerValue(((ColorValue)value).Red));
        registry.Property(type, "Green", "The green component, 0 to 255.", value => new IntegerValue(((ColorValue)value).Green));
        registry.Property(type, "Blue", "The blue component, 0 to 255.", value => new IntegerValue(((ColorValue)value).Blue));
        registry.Property(type, "Alpha", "The opacity, 0 to 1.", value => new NumberValue(((ColorValue)value).Alpha / 255.0));
        registry.Method(type, "WithAlpha(alpha)", "The color with another opacity from 0 to 1.", arguments =>
        {
            ColorValue color = arguments.Self<ColorValue>();
            return new ColorValue(color.Red, color.Green, color.Blue, ColorValue.ToByte(Ratio(arguments, 0) * 255));
        });
        registry.Method(type, "Lighten(amount)", "Raises the lightness by amount (0 to 1).", arguments => Shift(arguments.Self<ColorValue>(), arguments.Number(0)));
        registry.Method(type, "Darken(amount)", "Lowers the lightness by amount (0 to 1).", arguments => Shift(arguments.Self<ColorValue>(), -arguments.Number(0)));
        registry.Method(type, "Mix(other, ratio)", "Blends toward another color; ratio 0 is this color and 1 is the other.", arguments =>
        {
            ColorValue first = arguments.Self<ColorValue>();
            ColorValue second = arguments.As<ColorValue>(0);
            double ratio = Math.Clamp(arguments.Number(1), 0, 1);
            byte Blend(byte from, byte to)
                => ColorValue.ToByte(from + ((to - from) * ratio));

            return new ColorValue(Blend(first.Red, second.Red), Blend(first.Green, second.Green), Blend(first.Blue, second.Blue), Blend(first.Alpha, second.Alpha));
        });
        registry.Method(type, "ToHexadecimal()", "The color as #rrggbb, or #rrggbbaa when not opaque.", arguments => arguments.Self<ColorValue>().ToHexadecimal());
    }
}
