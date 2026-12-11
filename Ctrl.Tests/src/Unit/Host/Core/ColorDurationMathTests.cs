namespace Markwardt.ControlScript.Tests;

public sealed class ColorDurationMathTests
{
    private readonly CoreFixture fixture = new();

    [Theory]
    [InlineData("#f80", 255, 136, 0, 255)]
    [InlineData("#f808", 255, 136, 0, 136)]
    [InlineData("#ff8000", 255, 128, 0, 255)]
    [InlineData("#FF800080", 255, 128, 0, 128)]
    public void ColorsParseHexadecimalForms(string text, int red, int green, int blue, int alpha)
    {
        Assert.True(ColorValue.TryParse(text, out ColorValue? color));
        Assert.Equal([red, green, blue, alpha], [color!.Red, color.Green, color.Blue, color.Alpha]);
    }

    [Theory]
    [InlineData("ff8000")]
    [InlineData("#ff800")]
    [InlineData("#ff80008")]
    [InlineData("#gg0000")]
    [InlineData("#")]
    public void BadColorTextIsRejected(string text)
        => Assert.False(ColorValue.TryParse(text, out _));

    [Fact]
    public async Task ColorConstructors()
    {
        V.Eq(new ColorValue(10, 20, 30), await fixture.Call("Color", "FromRgb", V.I(10), V.I(20), V.I(30)));
        V.Eq(new ColorValue(10, 20, 30, 128), await fixture.Call("Color", "FromRgb", V.I(10), V.I(20), V.I(30), V.F(0.5)));
        V.Eq(new ColorValue(255, 0, 0), await fixture.Call("Color", "FromHsl", V.I(0), V.I(1), V.F(0.5)));
        V.Eq(new ColorValue(0, 255, 0), await fixture.Call("Color", "FromHsl", V.I(120), V.I(1), V.F(0.5)));
        V.Eq(new ColorValue(0, 0, 255, 0), await fixture.Call("Color", "FromHsl", V.I(240), V.I(1), V.F(0.5), V.I(0)));
        V.Eq(new ColorValue(128, 128, 128), await fixture.Call("Color", "FromHsl", V.I(0), V.I(0), V.F(0.5)));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Color", "FromRgb", V.I(256), V.I(0), V.I(0)));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Color", "FromRgb", V.I(0), V.I(0), V.I(0), V.I(2)));
    }

    [Fact]
    public async Task ColorMembers()
    {
        ColorValue color = new(10, 20, 30, 128);
        V.Eq(V.I(10), fixture.Property(color, "Red"));
        V.Eq(V.I(20), fixture.Property(color, "Green"));
        V.Eq(V.I(30), fixture.Property(color, "Blue"));
        V.Eq(V.F(128 / 255.0), fixture.Property(color, "Alpha"));
        V.Eq(V.S("#0a141e80"), await fixture.Method(color, "ToHexadecimal"));
        V.Eq(V.S("#0a141e"), await fixture.Method(new ColorValue(10, 20, 30), "ToHexadecimal"));
        V.Eq(new ColorValue(10, 20, 30, 255), await fixture.Method(color, "WithAlpha", V.I(1)));
    }

    [Fact]
    public async Task LightenDarkenAndMix()
    {
        V.Eq(new ColorValue(255, 255, 255), await fixture.Method(new ColorValue(128, 128, 128), "Lighten", V.I(1)));
        V.Eq(new ColorValue(0, 0, 0), await fixture.Method(new ColorValue(128, 128, 128), "Darken", V.I(1)));
        V.Eq(new ColorValue(0, 0, 0), await fixture.Method(new ColorValue(0, 0, 0), "Darken", V.F(0.3)));
        ColorValue lighter = (ColorValue)await fixture.Method(new ColorValue(255, 0, 0), "Lighten", V.F(0.2));
        Assert.True(lighter.Green > 0 && lighter.Red == 255);
        V.Eq(new ColorValue(128, 0, 128), await fixture.Method(new ColorValue(255, 0, 0), "Mix", new ColorValue(0, 0, 255), V.F(0.5)));
        V.Eq(new ColorValue(255, 0, 0), await fixture.Method(new ColorValue(255, 0, 0), "Mix", new ColorValue(0, 0, 255), V.I(0)));
    }

    [Fact]
    public async Task DurationConversions()
    {
        DurationValue duration = V.Sec(90);
        V.Eq(V.F(90000), await fixture.Method(duration, "ToMilliseconds"));
        V.Eq(V.F(90), await fixture.Method(duration, "ToSeconds"));
        V.Eq(V.F(1.5), await fixture.Method(duration, "ToMinutes"));
        V.Eq(V.F(0.025), await fixture.Method(duration, "ToHours"));
        V.Eq(V.F(90 / 86400.0), await fixture.Method(duration, "ToDays"));
    }

    [Theory]
    [InlineData("250Milliseconds", 250_000_000L)]
    [InlineData("1Millisecond", 1_000_000L)]
    [InlineData("1.5Seconds", 1_500_000_000L)]
    [InlineData("1Second", 1_000_000_000L)]
    [InlineData("2Minutes", 120_000_000_000L)]
    [InlineData("1Hour", 3_600_000_000_000L)]
    [InlineData("3Days", 259_200_000_000_000L)]
    public void DurationsParseFromUnits(string text, long nanoseconds)
    {
        Assert.True(DurationValue.TryParse(text, out DurationValue? duration));
        Assert.Equal(nanoseconds, duration!.Nanoseconds);
    }

    [Theory]
    [InlineData("5")]
    [InlineData("Seconds")]
    [InlineData("5Parsecs")]
    [InlineData("")]
    public void BadDurationTextIsRejected(string text)
        => Assert.False(DurationValue.TryParse(text, out _));

    [Fact]
    public async Task MathConstants()
    {
        V.Eq(V.F(Math.PI), fixture.Registry.FindProperty("Math", "Pi")!.Getter(null));
        V.Eq(V.F(Math.Tau), fixture.Registry.FindProperty("Math", "Tau")!.Getter(null));
        V.Eq(V.F(Math.E), fixture.Registry.FindProperty("Math", "Euler")!.Getter(null));
        V.Eq(V.F(double.PositiveInfinity), fixture.Registry.FindProperty("Math", "Infinity")!.Getter(null));
        Assert.True(double.IsNaN(((NumberValue)fixture.Registry.FindProperty("Math", "NotANumber")!.Getter(null)).Value));
        V.Eq(V.B(true), await fixture.Call("Math", "IsNotANumber", V.F(double.NaN)));
        V.Eq(V.B(false), await fixture.Call("Math", "IsNotANumber", V.I(1)));
    }

    [Fact]
    public async Task AbsoluteSignAndFloorDivide()
    {
        V.Eq(V.I(3), await fixture.Call("Math", "Absolute", V.I(-3)));
        Assert.IsType<IntegerValue>(await fixture.Call("Math", "Absolute", V.I(-3)));
        V.Eq(V.F(2.5), await fixture.Call("Math", "Absolute", V.F(-2.5)));
        await V.ThrowsTask("ArithmeticError", async () => await fixture.Call("Math", "Absolute", V.I(long.MinValue)));
        V.Eq(V.I(-1), await fixture.Call("Math", "Sign", V.I(-9)));
        V.Eq(V.I(0), await fixture.Call("Math", "Sign", V.F(0)));
        V.Eq(V.I(1), await fixture.Call("Math", "Sign", V.F(0.1)));
        V.Eq(V.I(3), await fixture.Call("Math", "FloorDivide", V.I(7), V.I(2)));
        V.Eq(V.I(-4), await fixture.Call("Math", "FloorDivide", V.I(-7), V.I(2)));
        V.Eq(V.I(-4), await fixture.Call("Math", "FloorDivide", V.I(7), V.I(-2)));
        V.Eq(V.I(3), await fixture.Call("Math", "FloorDivide", V.I(-6), V.I(-2)));
        await V.ThrowsTask("ArithmeticError", async () => await fixture.Call("Math", "FloorDivide", V.I(1), V.I(0)));
        await V.ThrowsTask("TypeError", async () => await fixture.Call("Math", "FloorDivide", V.F(1), V.I(1)));
    }

    [Fact]
    public async Task MinimumMaximumAndClamp()
    {
        V.Eq(V.I(1), await fixture.Call("Math", "Minimum", V.I(1), V.I(2)));
        V.Eq(V.I(2), await fixture.Call("Math", "Maximum", V.I(1), V.I(2)));
        V.Eq(V.F(0.5), await fixture.Call("Math", "Minimum", V.F(0.5), V.I(2)));
        V.Eq(V.Sec(2), await fixture.Call("Math", "Maximum", V.Sec(1), V.Sec(2)));
        V.Eq(V.I(5), await fixture.Call("Math", "Clamp", V.I(9), V.I(0), V.I(5)));
        V.Eq(V.I(0), await fixture.Call("Math", "Clamp", V.I(-9), V.I(0), V.I(5)));
        V.Eq(V.I(3), await fixture.Call("Math", "Clamp", V.I(3), V.I(0), V.I(5)));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Math", "Clamp", V.I(3), V.I(5), V.I(0)));
    }

    [Fact]
    public async Task RoundingFunctionsReturnIntegers()
    {
        V.Eq(V.I(2), await fixture.Call("Math", "Floor", V.F(2.7)));
        V.Eq(V.I(-3), await fixture.Call("Math", "Floor", V.F(-2.1)));
        V.Eq(V.I(3), await fixture.Call("Math", "Ceiling", V.F(2.1)));
        V.Eq(V.I(-2), await fixture.Call("Math", "Truncate", V.F(-2.9)));
        Assert.IsType<IntegerValue>(await fixture.Call("Math", "Floor", V.F(2.7)));
        V.Eq(V.I(5), await fixture.Call("Math", "Floor", V.I(5)));
        Assert.IsType<NumberValue>(await fixture.Call("Math", "Floor", V.F(1e30)));
    }

    [Fact]
    public async Task RoundIsIntegerWithoutDigitsAndFloatWithDigits()
    {
        V.Eq(V.I(3), await fixture.Call("Math", "Round", V.F(2.5)));
        V.Eq(V.I(-3), await fixture.Call("Math", "Round", V.F(-2.5)));
        Assert.IsType<IntegerValue>(await fixture.Call("Math", "Round", V.F(2.4)));
        V.Eq(V.F(3.14), await fixture.Call("Math", "Round", V.F(3.14159), V.I(2)));
        Assert.IsType<NumberValue>(await fixture.Call("Math", "Round", V.F(3.14159), V.I(2)));
        Assert.IsType<NumberValue>(await fixture.Call("Math", "Round", V.I(5), V.I(2)));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Math", "Round", V.F(1), V.I(-1)));
    }

    [Fact]
    public async Task PowersRootsAndLogarithms()
    {
        V.Eq(V.F(3), await fixture.Call("Math", "SquareRoot", V.I(9)));
        Assert.True(double.IsNaN(((NumberValue)await fixture.Call("Math", "SquareRoot", V.I(-1))).Value));
        V.Eq(V.I(8), await fixture.Call("Math", "Power", V.I(2), V.I(3)));
        V.Eq(V.F(Math.E), await fixture.Call("Math", "Exponential", V.I(1)));
        V.Eq(V.F(0), await fixture.Call("Math", "Logarithm", V.I(1)));
        V.Eq(V.F(3), await fixture.Call("Math", "Logarithm", V.I(8), V.I(2)));
    }

    [Fact]
    public async Task TrigonometryAndInterpolation()
    {
        V.Eq(V.F(0), await fixture.Call("Math", "Sine", V.I(0)));
        V.Eq(V.F(1), await fixture.Call("Math", "Cosine", V.I(0)));
        V.Eq(V.F(0), await fixture.Call("Math", "Tangent", V.I(0)));
        V.Eq(V.F(Math.PI / 2), await fixture.Call("Math", "ArcSine", V.I(1)));
        V.Eq(V.F(0), await fixture.Call("Math", "ArcCosine", V.I(1)));
        V.Eq(V.F(Math.PI / 4), await fixture.Call("Math", "ArcTangent", V.I(1)));
        V.Eq(V.F(Math.PI / 2), await fixture.Call("Math", "ArcTangent2", V.I(1), V.I(0)));
        V.Eq(V.F(15), await fixture.Call("Math", "Interpolate", V.I(10), V.I(20), V.F(0.5)));
    }

    [Fact]
    public async Task SeedMakesRandomReproducible()
    {
        await fixture.Call("Math", "Seed", V.I(42));
        List<ScriptValue> first = [await fixture.Call("Math", "Random"), await fixture.Call("Math", "RandomInteger", V.I(0), V.I(1000)), await fixture.Call("Math", "Random")];
        await fixture.Call("Math", "Seed", V.I(42));
        List<ScriptValue> second = [await fixture.Call("Math", "Random"), await fixture.Call("Math", "RandomInteger", V.I(0), V.I(1000)), await fixture.Call("Math", "Random")];
        for (int index = 0; index < first.Count; index++)
        {
            V.Eq(first[index], second[index]);
        }

        double value = ((NumberValue)first[0]).Value;
        Assert.InRange(value, 0, 0.9999999);
    }

    [Fact]
    public async Task RandomIntegerStaysInRangeAndChecksBounds()
    {
        for (int index = 0; index < 200; index++)
        {
            long value = ((IntegerValue)await fixture.Call("Math", "RandomInteger", V.I(3), V.I(6))).Value;
            Assert.InRange(value, 3, 5);
        }

        await V.ThrowsTask("ValueError", async () => await fixture.Call("Math", "RandomInteger", V.I(3), V.I(3)));
    }
}
