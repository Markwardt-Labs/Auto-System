namespace Markwardt.ControlScript.Tests;

public sealed class SdlKeyMapTests
{
    private readonly SdlKeyMap map = new();

    [Fact]
    public void LettersMapByName()
    {
        Assert.Equal(Key.A, map.MapKey(SDL3.SDL.Keycode.A));
        Assert.Equal(Key.S, map.MapKey(SDL3.SDL.Keycode.S));
        Assert.Equal(Key.Z, map.MapKey(SDL3.SDL.Keycode.Z));
    }

    [Fact]
    public void DigitsAndFunctionKeysMapByName()
    {
        Assert.Equal(Key.Digit0, map.MapKey(SDL3.SDL.Keycode.Alpha0));
        Assert.Equal(Key.Digit9, map.MapKey(SDL3.SDL.Keycode.Alpha9));
        Assert.Equal(Key.F1, map.MapKey(SDL3.SDL.Keycode.F1));
        Assert.Equal(Key.F12, map.MapKey(SDL3.SDL.Keycode.F12));
        Assert.Equal(Key.F13, map.MapKey(SDL3.SDL.Keycode.F13));
        Assert.Equal(Key.F24, map.MapKey(SDL3.SDL.Keycode.F24));
    }

    [Theory]
    [InlineData(SDL3.SDL.Keycode.Left, "Left")]
    [InlineData(SDL3.SDL.Keycode.Pageup, "PageUp")]
    [InlineData(SDL3.SDL.Keycode.Pagedown, "PageDown")]
    [InlineData(SDL3.SDL.Keycode.Return, "Enter")]
    [InlineData(SDL3.SDL.Keycode.KpEnter, "Enter")]
    [InlineData(SDL3.SDL.Keycode.Backspace, "Backspace")]
    [InlineData(SDL3.SDL.Keycode.Escape, "Escape")]
    [InlineData(SDL3.SDL.Keycode.Space, "Space")]
    [InlineData(SDL3.SDL.Keycode.Comma, "Comma")]
    [InlineData(SDL3.SDL.Keycode.Apostrophe, "Quote")]
    [InlineData(SDL3.SDL.Keycode.Grave, "Backquote")]
    [InlineData(SDL3.SDL.Keycode.LeftBracket, "BracketLeft")]
    [InlineData(SDL3.SDL.Keycode.RightBracket, "BracketRight")]
    [InlineData(SDL3.SDL.Keycode.Equals, "Equals")]
    [InlineData(SDL3.SDL.Keycode.Kp5, "Digit5")]
    public void NamedKeysMap(SDL3.SDL.Keycode code, string expected)
        => Assert.Equal(Enum.Parse<Key>(expected), map.MapKey(code));

    [Fact]
    public void KeysWithoutANameAreUnknown()
    {
        Assert.Equal(Key.Unknown, map.MapKey(SDL3.SDL.Keycode.Capslock));
        Assert.Equal(Key.Unknown, map.MapKey(SDL3.SDL.Keycode.LCtrl));
        Assert.Equal(Key.Unknown, map.MapKey(SDL3.SDL.Keycode.Unknown));
    }

    [Fact]
    public void EveryLanguageKeyHasASdlSource()
    {
        SDL3.SDL.Keycode[] samples = [SDL3.SDL.Keycode.A, SDL3.SDL.Keycode.Alpha1, SDL3.SDL.Keycode.F5, SDL3.SDL.Keycode.Up, SDL3.SDL.Keycode.Home, SDL3.SDL.Keycode.End, SDL3.SDL.Keycode.Insert, SDL3.SDL.Keycode.Delete, SDL3.SDL.Keycode.Tab, SDL3.SDL.Keycode.Period, SDL3.SDL.Keycode.Slash, SDL3.SDL.Keycode.Backslash, SDL3.SDL.Keycode.Minus, SDL3.SDL.Keycode.Semicolon];

        Assert.All(samples, sample => Assert.NotEqual(Key.Unknown, map.MapKey(sample)));
    }

    [Fact]
    public void ModifierMasksMapToFlags()
    {
        Assert.Equal(ModifierKey.None, map.MapModifiers(SDL3.SDL.Keymod.None));
        Assert.Equal(ModifierKey.Control, map.MapModifiers(SDL3.SDL.Keymod.LCtrl));
        Assert.Equal(ModifierKey.Control, map.MapModifiers(SDL3.SDL.Keymod.RCtrl));
        Assert.Equal(ModifierKey.Shift | ModifierKey.Alternate, map.MapModifiers(SDL3.SDL.Keymod.RShift | SDL3.SDL.Keymod.LAlt));
        Assert.Equal(ModifierKey.Super, map.MapModifiers(SDL3.SDL.Keymod.LGUI));
        Assert.Equal(ModifierKey.None, map.MapModifiers(SDL3.SDL.Keymod.Caps | SDL3.SDL.Keymod.Num));
    }

    [Fact]
    public void ModifierKeysMapToTheirModifier()
    {
        Assert.Equal(ModifierKey.Control, map.MapModifierKey(SDL3.SDL.Keycode.RCtrl));
        Assert.Equal(ModifierKey.Shift, map.MapModifierKey(SDL3.SDL.Keycode.LShift));
        Assert.Equal(ModifierKey.Alternate, map.MapModifierKey(SDL3.SDL.Keycode.LAlt));
        Assert.Equal(ModifierKey.Super, map.MapModifierKey(SDL3.SDL.Keycode.RGUI));
        Assert.Equal(ModifierKey.None, map.MapModifierKey(SDL3.SDL.Keycode.A));
    }
}
