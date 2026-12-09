namespace Markwardt.ControlScript.Tests;

public sealed class CompositorKeysTests
{
    private readonly CompositorKeys keys = new();

    [Theory]
    [InlineData("A", "a")]
    [InlineData("Z", "z")]
    [InlineData("Digit0", "0")]
    [InlineData("Digit7", "7")]
    [InlineData("F1", "f1")]
    [InlineData("F12", "f12")]
    [InlineData("F13", "183")]
    [InlineData("F24", "194")]
    [InlineData("Enter", "enter")]
    [InlineData("Escape", "escape")]
    [InlineData("Left", "left")]
    [InlineData("Home", "102")]
    [InlineData("PageDown", "109")]
    [InlineData("Comma", "51")]
    [InlineData("BracketRight", "27")]
    public void KeysMapToTheNamesOrCodesTheCompositorAccepts(string key, string expected)
        => Assert.Equal(expected, keys.Key(key));

    [Fact]
    public void EveryKeyMemberHasAMapping()
        => Assert.All(BuiltinEnumerations.Key.Members, member => Assert.False(string.IsNullOrEmpty(keys.Key(member.Name))));

    [Fact]
    public void AnUnknownKeyIsAValueError()
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => keys.Key("Banana")).Error.Kind.Name);

    [Theory]
    [InlineData("Shift", "Shift", "shift")]
    [InlineData("Control", "Control", "ctrl")]
    [InlineData("Alternate", "Alt", "alt")]
    [InlineData("Super", "Super", "super")]
    public void ModifiersMapForGrabsAndForPresses(string modifier, string grab, string press)
    {
        Assert.Equal(grab, keys.Grab(modifier));
        Assert.Equal(press, keys.Press(modifier));
    }

    [Fact]
    public void AnUnknownModifierIsAValueError()
    {
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => keys.Grab("Hyper")).Error.Kind.Name);
        Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => keys.Press("Hyper")).Error.Kind.Name);
    }

    [Theory]
    [InlineData("Left", "left")]
    [InlineData("Middle", "middle")]
    public void ButtonsAreLowercase(string button, string expected)
        => Assert.Equal(expected, keys.Button(button));
}
