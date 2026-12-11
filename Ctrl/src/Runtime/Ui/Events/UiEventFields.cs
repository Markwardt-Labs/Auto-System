namespace Markwardt.ControlScript;

/// <summary>
/// Builds the payload fields of UI events from the platform's event arguments.
/// </summary>
internal interface IUiEventFields
{
    /// <summary>
    /// Builds the fields of a pointer event.
    /// </summary>
    /// <param name="args">The platform arguments.</param>
    /// <returns>The fields in the order the library lists them.</returns>
    IReadOnlyList<KeyValuePair<string, ScriptValue>> Pointer(UiPointerArgs args);

    /// <summary>
    /// Builds the fields of a key event.
    /// </summary>
    /// <param name="args">The platform arguments.</param>
    /// <param name="text">The text the key produced, if known.</param>
    /// <returns>The fields.</returns>
    IReadOnlyList<KeyValuePair<string, ScriptValue>> Key(UiKeyArgs args, string text = "");

    /// <summary>
    /// Builds the fields of a wheel event.
    /// </summary>
    /// <param name="args">The platform arguments.</param>
    /// <returns>The fields.</returns>
    IReadOnlyList<KeyValuePair<string, ScriptValue>> Wheel(UiWheelArgs args);

    /// <summary>
    /// Builds a list of the modifier members that are set.
    /// </summary>
    /// <param name="modifiers">The modifiers.</param>
    /// <returns>The list of <c>ModifierKey</c> members.</returns>
    ListValue Modifiers(ModifierKey modifiers);

    /// <summary>
    /// Builds one field.
    /// </summary>
    /// <param name="name">The field name.</param>
    /// <param name="value">The value.</param>
    /// <returns>A single-field payload.</returns>
    IReadOnlyList<KeyValuePair<string, ScriptValue>> Single(string name, ScriptValue value);
}

/// <inheritdoc />
internal sealed class UiEventFields : IUiEventFields
{
    private readonly EnumerationType mouseButtons = BuiltinEnumerations.Find("MouseButton")!;
    private readonly EnumerationType modifierKeys = BuiltinEnumerations.Find("ModifierKey")!;

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Pointer(UiPointerArgs args)
        =>
        [
            Field("X", new NumberValue(args.X)),
            Field("Y", new NumberValue(args.Y)),
            Field("WindowX", new NumberValue(args.WindowX)),
            Field("WindowY", new NumberValue(args.WindowY)),
            Field("Button", mouseButtons.Member(args.Button.ToString())),
            Field("ClickCount", new IntegerValue(args.ClickCount)),
            Field("Modifiers", Modifiers(args.Modifiers)),
        ];

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Key(UiKeyArgs args, string text = "")
        =>
        [
            Field("Key", BuiltinEnumerations.Key.Find(args.Key.ToString()) is EnumerationMember member ? member : NullValue.Instance),
            Field("Text", new TextValue(text)),
            Field("Modifiers", Modifiers(args.Modifiers)),
            Field("Repeat", ConditionValue.Of(args.Repeat)),
        ];

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Wheel(UiWheelArgs args)
        =>
        [
            Field("X", new NumberValue(args.X)),
            Field("Y", new NumberValue(args.Y)),
            Field("DeltaX", new NumberValue(args.DeltaX)),
            Field("DeltaY", new NumberValue(args.DeltaY)),
            Field("Modifiers", Modifiers(args.Modifiers)),
        ];

    /// <inheritdoc />
    public ListValue Modifiers(ModifierKey modifiers)
        => ListValue.Of(modifiers.ToList().Select(modifier => (ScriptValue)modifierKeys.Member(modifier.ToString())));

    /// <inheritdoc />
    public IReadOnlyList<KeyValuePair<string, ScriptValue>> Single(string name, ScriptValue value)
        => [Field(name, value)];

    private KeyValuePair<string, ScriptValue> Field(string name, ScriptValue value)
        => new(name, value);
}
