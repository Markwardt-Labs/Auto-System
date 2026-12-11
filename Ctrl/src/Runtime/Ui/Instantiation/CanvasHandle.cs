namespace Markwardt.ControlScript;

/// <summary>
/// The canvas a <c>Draw</c> handler receives: <c>Width</c>, <c>Height</c> and the drawing methods of the library, recorded as commands.
/// </summary>
internal sealed class CanvasHandle : TypeValue
{
    /// <summary>
    /// Creates a canvas that records into a recorder.
    /// </summary>
    /// <param name="recorder">The recorder.</param>
    /// <param name="converter">Converts script values to scene values.</param>
    /// <param name="measurer">Measures text for <c>MeasureText</c>.</param>
    public CanvasHandle(ICanvasRecorder recorder, ISceneValueConverter converter, ITextMeasurer measurer)
    {
        this.recorder = recorder;
        this.converter = converter;
        this.measurer = measurer;
        methods = new Dictionary<string, Action<IReadOnlyList<ScriptValue>>>
        {
            ["FillRectangle"] = a => recorder.FillRectangle(Num(a, 0), Num(a, 1), Num(a, 2), Num(a, 3), Col(a, 4)),
            ["StrokeRectangle"] = a => recorder.StrokeRectangle(Num(a, 0), Num(a, 1), Num(a, 2), Num(a, 3), Col(a, 4), Num(a, 5, 1)),
            ["FillRoundedRectangle"] = a => recorder.FillRoundedRectangle(Num(a, 0), Num(a, 1), Num(a, 2), Num(a, 3), Num(a, 4), Col(a, 5)),
            ["FillCircle"] = a => recorder.FillCircle(Num(a, 0), Num(a, 1), Num(a, 2), Col(a, 3)),
            ["StrokeCircle"] = a => recorder.StrokeCircle(Num(a, 0), Num(a, 1), Num(a, 2), Col(a, 3), Num(a, 4, 1)),
            ["DrawLine"] = a => recorder.DrawLine(Num(a, 0), Num(a, 1), Num(a, 2), Num(a, 3), Col(a, 4), Num(a, 5, 1)),
            ["DrawPolyline"] = a => recorder.DrawPolyline(Points(a, 0), Col(a, 1), Num(a, 2, 1)),
            ["FillPolygon"] = a => recorder.FillPolygon(Points(a, 0), Col(a, 1)),
            ["DrawText"] = a => recorder.DrawText(Num(a, 0), Num(a, 1), a[2].ToText(), Col(a, 3), Num(a, 4, 14), Families(a, 5), Flag(a, 6), Flag(a, 7)),
            ["DrawImage"] = a => recorder.DrawImage(a[0].ToText(), Num(a, 1), Num(a, 2), a.Count > 3 && a[3] is not NullValue ? Num(a, 3) : null, a.Count > 4 && a[4] is not NullValue ? Num(a, 4) : null),
            ["Clip"] = a => recorder.Clip(Num(a, 0), Num(a, 1), Num(a, 2), Num(a, 3)),
            ["Save"] = _ => recorder.Save(),
            ["Restore"] = _ => recorder.Restore(),
            ["Translate"] = a => recorder.Translate(Num(a, 0), Num(a, 1)),
            ["Scale"] = a => recorder.Scale(Num(a, 0), a.Count > 1 && a[1] is not NullValue ? Num(a, 1) : null),
        };
    }

    private readonly ICanvasRecorder recorder;
    private readonly ISceneValueConverter converter;
    private readonly ITextMeasurer measurer;
    private readonly Dictionary<string, Action<IReadOnlyList<ScriptValue>>> methods;

    /// <inheritdoc />
    public override string Name => "Canvas";

    /// <inheritdoc />
    public override string TypeName => "Canvas";

    /// <inheritdoc />
    public override ScriptValue GetMember(string name)
    {
        switch (name)
        {
            case "Width":
                return new NumberValue(recorder.Width);
            case "Height":
                return new NumberValue(recorder.Height);
        }

        if (name == "MeasureText")
        {
            return new FunctionValue(new NativeCallable(name, (arguments, _) => ValueTask.FromResult(Measure(arguments.Positional))));
        }

        if (methods.TryGetValue(name, out Action<IReadOnlyList<ScriptValue>>? method))
        {
            return new FunctionValue(new NativeCallable(name, (arguments, _) =>
            {
                method(arguments.Positional);
                return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
            }));
        }

        throw ScriptException.TypeError($"A canvas has no member '{name}'.{methods.Keys.Concat(["Width", "Height", "MeasureText"]).DidYouMean(name)}");
    }

    private double Num(IReadOnlyList<ScriptValue> arguments, int index, double fallback = 0)
        => index >= arguments.Count ? fallback : arguments[index] switch
        {
            IntegerValue integer => integer.Value,
            NumberValue number => number.Value,
            NullValue => fallback,
            ScriptValue other => throw ScriptException.TypeError($"Canvas argument {index + 1} must be a number but is {other.TypeName}"),
        };

    private ScriptValue Measure(IReadOnlyList<ScriptValue> arguments)
    {
        SceneTextStyle style = new() { Size = Num(arguments, 1, 14), Families = Families(arguments, 2) ?? ["sans-serif"], Weight = Flag(arguments, 3) ? 700 : 400, Italic = Flag(arguments, 4) };
        return ListValue.Of([new NumberValue(measurer.MeasureWidth(arguments.Count > 0 ? arguments[0].ToText() : string.Empty, style)), new NumberValue(style.LineHeightPixels)]);
    }

    private IReadOnlyList<string>? Families(IReadOnlyList<ScriptValue> arguments, int index)
        => index >= arguments.Count ? null : arguments[index] switch
        {
            NullValue => null,
            TextValue name => [name.Text],
            ListValue list => [.. list.Items.Select(item => item is TextValue family ? family.Text : throw ScriptException.TypeError("A font is a family name or a list of family names"))],
            ScriptValue other => throw ScriptException.TypeError($"Canvas argument {index + 1} must be a font family name or a list of them but is {other.TypeName}"),
        };

    private bool Flag(IReadOnlyList<ScriptValue> arguments, int index)
        => index < arguments.Count && arguments[index] is ConditionValue { Value: true };

    private SceneColor Col(IReadOnlyList<ScriptValue> arguments, int index)
        => index < arguments.Count && arguments[index] is ColorValue color ? converter.ToColor(color) : throw ScriptException.TypeError($"Canvas argument {index + 1} must be a Color");

    private IEnumerable<ScenePoint> Points(IReadOnlyList<ScriptValue> arguments, int index)
        => arguments[index] is ListValue list
            ? list.Items.Select(point => point is ListValue { Count: 2 } pair ? new ScenePoint(Num([pair[0]], 0), Num([pair[1]], 0)) : throw ScriptException.TypeError("A point is [x, y]"))
            : throw ScriptException.TypeError("Points must be a list of [x, y]");
}
