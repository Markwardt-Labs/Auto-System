namespace Markwardt.ControlScript.Tests;

public sealed class UiEventFieldsTests
{
    private readonly UiEventFields fields = new();

    private UiPointerArgs Pointer(MouseButton button = MouseButton.Left, int clicks = 1, ModifierKey modifiers = ModifierKey.None)
        => new() { X = 3, Y = 4, WindowX = 30, WindowY = 40, Button = button, ClickCount = clicks, Modifiers = modifiers };

    private ScriptValue Field(IReadOnlyList<KeyValuePair<string, ScriptValue>> list, string name)
        => list.First(entry => entry.Key == name).Value;

    [Fact]
    public void PointerFieldsAreInTheDocumentedOrder()
        => Assert.Equal(["X", "Y", "WindowX", "WindowY", "Button", "ClickCount", "Modifiers"], fields.Pointer(Pointer()).Select(entry => entry.Key));

    [Fact]
    public void PointerCoordinatesAreFloats()
    {
        IReadOnlyList<KeyValuePair<string, ScriptValue>> list = fields.Pointer(Pointer());

        Assert.Equal(3, ((NumberValue)Field(list, "X")).Value);
        Assert.Equal(4, ((NumberValue)Field(list, "Y")).Value);
        Assert.Equal(30, ((NumberValue)Field(list, "WindowX")).Value);
        Assert.Equal(40, ((NumberValue)Field(list, "WindowY")).Value);
    }

    [Theory]
    [InlineData("Left")]
    [InlineData("Right")]
    [InlineData("Middle")]
    public void PointerButtonIsAMouseButtonMember(string name)
        => Assert.Equal(name, ((EnumerationMember)Field(fields.Pointer(Pointer(Enum.Parse<MouseButton>(name))), "Button")).Name);

    [Fact]
    public void PointerClickCountIsAnInteger()
        => Assert.Equal(2, ((IntegerValue)Field(fields.Pointer(Pointer(clicks: 2)), "ClickCount")).Value);

    [Fact]
    public void PointerModifiersAreAListOfModifierKeyMembers()
    {
        ListValue modifiers = (ListValue)Field(fields.Pointer(Pointer(modifiers: ModifierKey.Control | ModifierKey.Shift)), "Modifiers");

        Assert.Equal(["Control", "Shift"], modifiers.Items.Select(item => ((EnumerationMember)item).Name).Order());
    }

    [Fact]
    public void NoModifiersIsAnEmptyList()
        => Assert.Empty(fields.Modifiers(ModifierKey.None).Items);

    [Fact]
    public void KeyFieldsCarryTheKeyTextModifiersAndRepeat()
    {
        IReadOnlyList<KeyValuePair<string, ScriptValue>> list = fields.Key(new UiKeyArgs { Key = Key.Enter, Modifiers = ModifierKey.Alternate, Repeat = true }, "\n");

        Assert.Equal(["Key", "Text", "Modifiers", "Repeat"], list.Select(entry => entry.Key));
        Assert.Equal("Enter", ((EnumerationMember)Field(list, "Key")).Name);
        Assert.Equal("\n", ((TextValue)Field(list, "Text")).Text);
        Assert.True(((ConditionValue)Field(list, "Repeat")).Value);
        Assert.Single(((ListValue)Field(list, "Modifiers")).Items);
    }

    [Fact]
    public void KeyTextDefaultsToEmpty()
        => Assert.Equal(string.Empty, ((TextValue)Field(fields.Key(new UiKeyArgs { Key = Key.A, Modifiers = ModifierKey.None, Repeat = false }), "Text")).Text);

    [Fact]
    public void WheelFieldsCarryPositionAndDeltas()
    {
        IReadOnlyList<KeyValuePair<string, ScriptValue>> list = fields.Wheel(new UiWheelArgs { X = 1, Y = 2, DeltaX = 0.5, DeltaY = -3, Modifiers = ModifierKey.None });

        Assert.Equal(["X", "Y", "DeltaX", "DeltaY", "Modifiers"], list.Select(entry => entry.Key));
        Assert.Equal(-3, ((NumberValue)Field(list, "DeltaY")).Value);
        Assert.Equal(0.5, ((NumberValue)Field(list, "DeltaX")).Value);
    }

    [Fact]
    public void SingleBuildsAOneFieldPayload()
    {
        IReadOnlyList<KeyValuePair<string, ScriptValue>> list = fields.Single("Index", new IntegerValue(4));

        KeyValuePair<string, ScriptValue> only = Assert.Single(list);
        Assert.Equal("Index", only.Key);
        Assert.Equal(4, ((IntegerValue)only.Value).Value);
    }
}
