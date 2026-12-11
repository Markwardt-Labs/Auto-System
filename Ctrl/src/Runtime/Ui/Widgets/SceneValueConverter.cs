namespace Markwardt.ControlScript;

/// <summary>
/// Converts script values to the plain values scene nodes store, and back for event payloads and refs.
/// </summary>
internal interface ISceneValueConverter
{
    /// <summary>
    /// Converts a script value to the representation a scene property holds: numbers, text, booleans, <see cref="SceneColor"/>, enumeration member names, lists and shadows.
    /// </summary>
    /// <param name="value">The script value.</param>
    /// <returns>The scene value, or <see langword="null" /> for null.</returns>
    object? ToScene(ScriptValue value);

    /// <summary>
    /// Converts a scene value back to a script value.
    /// </summary>
    /// <param name="value">The scene value.</param>
    /// <returns>The script value.</returns>
    ScriptValue FromScene(object? value);

    /// <summary>
    /// Converts a script color to a scene color.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>The scene color.</returns>
    SceneColor ToColor(ColorValue color);

    /// <summary>
    /// Converts a scene color to a script color.
    /// </summary>
    /// <param name="color">The scene color.</param>
    /// <returns>The script color.</returns>
    ColorValue FromColor(SceneColor color);
}

/// <inheritdoc />
internal sealed class SceneValueConverter : ISceneValueConverter
{
    /// <inheritdoc />
    public object? ToScene(ScriptValue value)
        => value switch
        {
            NullValue => null,
            ConditionValue boolean => boolean.Value,
            IntegerValue integer => integer.Value,
            NumberValue number => number.Value,
            TextValue text => text.Text,
            ColorValue color => ToColor(color),
            GradientValue gradient => new SceneGradient { Angle = gradient.Angle, Stops = [.. gradient.Stops.Select(stop => new SceneGradientStop(stop.Key, ToColor(stop.Value)))] },
            DurationValue duration => duration.Nanoseconds / 1_000_000.0,
            PercentValue percent => percent.Value.ToString("R", CultureInfo.InvariantCulture) + "%",
            EnumerationMember member => member.Name,
            RecordValue { Type.Name: "Shadow" } shadow => ToShadow(shadow),
            ListValue list => ToList(list),
            MapValue map => map.Entries.ToDictionary(entry => entry.Key, entry => ToScene(entry.Value)),
            _ => value,
        };

    /// <inheritdoc />
    public ScriptValue FromScene(object? value)
        => value switch
        {
            null => NullValue.Instance,
            ScriptValue script => script,
            bool boolean => ConditionValue.Of(boolean),
            int number => new IntegerValue(number),
            long number => new IntegerValue(number),
            double number => new NumberValue(number),
            string text => new TextValue(text),
            SceneColor color => FromColor(color),
            _ => new TextValue(value.ToString() ?? string.Empty),
        };

    /// <inheritdoc />
    public SceneColor ToColor(ColorValue color)
        => new(color.Red, color.Green, color.Blue, color.Alpha);

    /// <inheritdoc />
    public ColorValue FromColor(SceneColor color)
        => new(color.R, color.G, color.B, color.A);

    private SceneShadow ToShadow(RecordValue shadow)
        => new()
        {
            X = Number(shadow.Get("X")),
            Y = Number(shadow.Get("Y")),
            Blur = Number(shadow.Get("Blur")),
            Spread = Number(shadow.Get("Spread")),
            Color = shadow.Get("Color") is ColorValue color ? ToColor(color) : SceneColor.Black,
        };

    private double Number(ScriptValue value)
        => value switch
        {
            IntegerValue integer => integer.Value,
            NumberValue number => number.Value,
            _ => 0,
        };

    private object ToList(ListValue list)
    {
        List<object?> items = [.. list.Items.Select(ToScene)];
        return items.Count > 0 && items.All(item => item is SceneShadow) ? items.Cast<SceneShadow>().ToList() : items;
    }
}
