namespace Markwardt.ControlScript.Tests;

public sealed class SceneValueConverterTests
{
    private readonly SceneValueConverter converter = new();

    [Fact]
    public void NullBecomesNull()
        => Assert.Null(converter.ToScene(NullValue.Instance));

    [Fact]
    public void BooleansIntegersFloatsAndTextAreConvertedToPlainValues()
    {
        Assert.Equal(true, converter.ToScene(BooleanValue.True));
        Assert.Equal(5L, converter.ToScene(new IntegerValue(5)));
        Assert.Equal(2.5, converter.ToScene(new FloatValue(2.5)));
        Assert.Equal("text", converter.ToScene(new StringValue("text")));
    }

    [Fact]
    public void ColorsBecomeSceneColors()
    {
        object? converted = converter.ToScene(new ColorValue(10, 20, 30, 255));

        Assert.Equal(new SceneColor(10, 20, 30, 255), converted);
    }

    [Fact]
    public void DurationsBecomeMilliseconds()
        => Assert.Equal(150.0, converter.ToScene(DurationValue.FromTimeSpan(TimeSpan.FromMilliseconds(150))));

    [Fact]
    public void PercentsKeepTheirSuffix()
        => Assert.Equal("30%", converter.ToScene(new PercentValue(30)));

    [Fact]
    public void EnumerationMembersBecomeTheirNames()
        => Assert.Equal("Center", converter.ToScene(BuiltinEnumerations.Find("Alignment")!.Member("Center")));

    [Fact]
    public void ListsBecomeListsOfConvertedItems()
    {
        List<object?> items = Assert.IsType<List<object?>>(converter.ToScene(ListValue.Of([new IntegerValue(1), new StringValue("a")])));

        Assert.Equal([1L, "a"], items);
    }

    [Fact]
    public void ListsOfShadowsBecomeShadowLists()
    {
        RecordValue shadow = new(UiTypes.Shadow, [new IntegerValue(0), new IntegerValue(4), new IntegerValue(8), new IntegerValue(1), new ColorValue(0, 0, 0, 64)]);

        List<SceneShadow> shadows = Assert.IsType<List<SceneShadow>>(converter.ToScene(ListValue.Of([shadow])));

        Assert.Equal(4, shadows[0].Y);
        Assert.Equal(8, shadows[0].Blur);
        Assert.Equal(64, shadows[0].Color.A);
    }

    [Fact]
    public void ASingleShadowRecordConvertsToASceneShadow()
    {
        RecordValue shadow = new(UiTypes.Shadow, [new IntegerValue(1), new IntegerValue(2), new IntegerValue(3), new IntegerValue(4), new ColorValue(255, 0, 0, 255)]);

        SceneShadow converted = Assert.IsType<SceneShadow>(converter.ToScene(shadow));

        Assert.Equal(1, converted.X);
        Assert.Equal(2, converted.Y);
        Assert.Equal(4, converted.Spread);
    }

    [Fact]
    public void GradientsKeepAngleAndStops()
    {
        GradientValue gradient = new(45, [new KeyValuePair<double, ColorValue>(0, new ColorValue(255, 0, 0, 255)), new KeyValuePair<double, ColorValue>(1, new ColorValue(0, 0, 255, 255))]);

        SceneGradient converted = Assert.IsType<SceneGradient>(converter.ToScene(gradient));

        Assert.Equal(45, converted.Angle);
        Assert.Equal(2, converted.Stops.Count);
    }

    [Fact]
    public void FromSceneMapsPlainValuesBack()
    {
        Assert.IsType<NullValue>(converter.FromScene(null));
        Assert.True(((BooleanValue)converter.FromScene(true)).Value);
        Assert.Equal(3, ((IntegerValue)converter.FromScene(3)).Value);
        Assert.Equal(3, ((IntegerValue)converter.FromScene(3L)).Value);
        Assert.Equal(1.5, ((FloatValue)converter.FromScene(1.5)).Value);
        Assert.Equal("t", ((StringValue)converter.FromScene("t")).Text);
    }

    [Fact]
    public void FromSceneMapsSceneColorsToColors()
    {
        ColorValue color = Assert.IsType<ColorValue>(converter.FromScene(new SceneColor(1, 2, 3, 4)));

        Assert.Equal(1, color.Red);
        Assert.Equal(4, color.Alpha);
    }

    [Fact]
    public void FromSceneKeepsScriptValues()
    {
        StringValue text = new("x");

        Assert.Same(text, converter.FromScene(text));
    }

    [Fact]
    public void FromSceneOfOtherObjectsUsesTheirTextForm()
        => Assert.Equal("Primary", ((StringValue)converter.FromScene(ScenePositionMode.Absolute.ToString().Replace("Absolute", "Primary"))).Text);

    [Fact]
    public void ColorConversionsRoundTrip()
    {
        ColorValue color = new(9, 8, 7, 6);

        ColorValue back = converter.FromColor(converter.ToColor(color));

        Assert.Equal(color.Red, back.Red);
        Assert.Equal(color.Green, back.Green);
        Assert.Equal(color.Blue, back.Blue);
        Assert.Equal(color.Alpha, back.Alpha);
    }

    [Fact]
    public void MapsBecomeDictionaries()
    {
        MapValue map = new();
        map.Set("a", new IntegerValue(1));

        Dictionary<string, object?> converted = Assert.IsType<Dictionary<string, object?>>(converter.ToScene(map));

        Assert.Equal(1L, converted["a"]);
    }
}
