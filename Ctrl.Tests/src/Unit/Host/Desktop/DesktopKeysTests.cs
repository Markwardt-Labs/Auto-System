namespace Markwardt.ControlScript.Tests;

public sealed class DesktopKeysTests
{
    private readonly DesktopKeys keys = new();

    public static TheoryData<string> AllKeys()
    {
        TheoryData<string> data = [];
        foreach (EnumerationMember member in BuiltinEnumerations.Key.Members)
        {
            data.Add(member.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllKeys))]
    public void EveryKeyHasAnXKeysym(string key)
        => Assert.False(string.IsNullOrWhiteSpace(keys.Keysym(key)));

    [Theory]
    [InlineData("A", "a")]
    [InlineData("Z", "z")]
    [InlineData("Digit0", "0")]
    [InlineData("Digit9", "9")]
    [InlineData("F1", "F1")]
    [InlineData("F12", "F12")]
    [InlineData("F24", "F24")]
    [InlineData("PageUp", "Prior")]
    [InlineData("PageDown", "Next")]
    [InlineData("Backspace", "BackSpace")]
    [InlineData("Enter", "Return")]
    [InlineData("Space", "space")]
    [InlineData("Comma", "comma")]
    [InlineData("Period", "period")]
    [InlineData("Slash", "slash")]
    [InlineData("Backslash", "backslash")]
    [InlineData("Minus", "minus")]
    [InlineData("Equals", "equal")]
    [InlineData("Semicolon", "semicolon")]
    [InlineData("Quote", "apostrophe")]
    [InlineData("Backquote", "grave")]
    [InlineData("BracketLeft", "bracketleft")]
    [InlineData("BracketRight", "bracketright")]
    [InlineData("Left", "Left")]
    [InlineData("Home", "Home")]
    [InlineData("Escape", "Escape")]
    [InlineData("Tab", "Tab")]
    [InlineData("Delete", "Delete")]
    [InlineData("Insert", "Insert")]
    public void KeysMapToTheirKeysyms(string key, string keysym)
        => Assert.Equal(keysym, keys.Keysym(key));

    [Theory]
    [InlineData("")]
    [InlineData("Nonsense")]
    [InlineData("a")]
    [InlineData("F0")]
    [InlineData("F25")]
    [InlineData("Digit")]
    [InlineData("--help")]
    public void UnknownKeysAreAValueError(string key)
        => Assert.Equal("ValueError", Assert.Throws<ScriptException>(() => keys.Keysym(key)).Error.Kind.Name);

    [Theory]
    [InlineData("Control", "ctrl", 4u)]
    [InlineData("Shift", "shift", 1u)]
    [InlineData("Alternate", "alt", 8u)]
    [InlineData("Super", "super", 64u)]
    public void ModifiersMapToToolNamesAndMasks(string modifier, string name, uint mask)
    {
        Assert.Equal(name, keys.Modifier(modifier));
        Assert.Equal(mask, keys.Mask(modifier));
    }

    [Theory]
    [InlineData("Meta")]
    [InlineData("")]
    public void UnknownModifiersAreAValueError(string modifier)
    {
        Assert.Throws<ScriptException>(() => keys.Modifier(modifier));
        Assert.Throws<ScriptException>(() => keys.Mask(modifier));
    }

    [Fact]
    public void EveryModifierMemberIsKnown()
    {
        foreach (EnumerationMember member in BuiltinEnumerations.Find("ModifierKey")!.Members)
        {
            Assert.NotEmpty(keys.Modifier(member.Name));
        }
    }

    [Theory]
    [InlineData("S", "Control", "ctrl+s")]
    [InlineData("Space", "Control,Alternate", "ctrl+alt+space")]
    [InlineData("F5", "", "F5")]
    [InlineData("Enter", "Shift,Super", "shift+super+Return")]
    [InlineData("A", "Control,Control", "ctrl+a")]
    public void ChordsJoinModifiersAndKey(string key, string modifiers, string chord)
        => Assert.Equal(chord, keys.Chord(key, modifiers.Length == 0 ? [] : modifiers.Split(',')));
}
