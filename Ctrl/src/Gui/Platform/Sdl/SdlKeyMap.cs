namespace Markwardt.ControlScript;

/// <summary>
/// Translates SDL key codes and modifier masks into the language's <see cref="Key" /> and <see cref="ModifierKey" />.
/// </summary>
internal interface ISdlKeyMap
{
    /// <summary>
    /// Maps an SDL key code to a key.
    /// </summary>
    /// <param name="code">The SDL key code, which follows the keyboard layout.</param>
    /// <returns>The key, or <see cref="Key.Unknown" /> for a key the language has no name for.</returns>
    Key MapKey(SDL3.SDL.Keycode code);

    /// <summary>
    /// Maps an SDL modifier mask to modifier flags.
    /// </summary>
    /// <param name="modifiers">The SDL modifier mask.</param>
    /// <returns>The modifier flags.</returns>
    ModifierKey MapModifiers(SDL3.SDL.Keymod modifiers);

    /// <summary>
    /// Maps an SDL key code of a modifier key itself to its modifier.
    /// </summary>
    /// <param name="code">The SDL key code.</param>
    /// <returns>The modifier, or <see cref="ModifierKey.None" /> when the key is not a modifier.</returns>
    ModifierKey MapModifierKey(SDL3.SDL.Keycode code);
}

/// <inheritdoc />
internal sealed class SdlKeyMap : ISdlKeyMap
{
    private readonly Dictionary<SDL3.SDL.Keycode, Key> keys = new()
    {
        [SDL3.SDL.Keycode.Left] = Key.Left,
        [SDL3.SDL.Keycode.Right] = Key.Right,
        [SDL3.SDL.Keycode.Up] = Key.Up,
        [SDL3.SDL.Keycode.Down] = Key.Down,
        [SDL3.SDL.Keycode.Home] = Key.Home,
        [SDL3.SDL.Keycode.End] = Key.End,
        [SDL3.SDL.Keycode.Pageup] = Key.PageUp,
        [SDL3.SDL.Keycode.Pagedown] = Key.PageDown,
        [SDL3.SDL.Keycode.Insert] = Key.Insert,
        [SDL3.SDL.Keycode.Delete] = Key.Delete,
        [SDL3.SDL.Keycode.Backspace] = Key.Backspace,
        [SDL3.SDL.Keycode.Return] = Key.Enter,
        [SDL3.SDL.Keycode.KpEnter] = Key.Enter,
        [SDL3.SDL.Keycode.Tab] = Key.Tab,
        [SDL3.SDL.Keycode.Escape] = Key.Escape,
        [SDL3.SDL.Keycode.Space] = Key.Space,
        [SDL3.SDL.Keycode.Comma] = Key.Comma,
        [SDL3.SDL.Keycode.Period] = Key.Period,
        [SDL3.SDL.Keycode.Slash] = Key.Slash,
        [SDL3.SDL.Keycode.Backslash] = Key.Backslash,
        [SDL3.SDL.Keycode.Minus] = Key.Minus,
        [SDL3.SDL.Keycode.Equals] = Key.Equals,
        [SDL3.SDL.Keycode.Semicolon] = Key.Semicolon,
        [SDL3.SDL.Keycode.Apostrophe] = Key.Quote,
        [SDL3.SDL.Keycode.Grave] = Key.Backquote,
        [SDL3.SDL.Keycode.LeftBracket] = Key.BracketLeft,
        [SDL3.SDL.Keycode.RightBracket] = Key.BracketRight,
        [SDL3.SDL.Keycode.Kp0] = Key.Digit0,
        [SDL3.SDL.Keycode.Kp1] = Key.Digit1,
        [SDL3.SDL.Keycode.Kp2] = Key.Digit2,
        [SDL3.SDL.Keycode.Kp3] = Key.Digit3,
        [SDL3.SDL.Keycode.Kp4] = Key.Digit4,
        [SDL3.SDL.Keycode.Kp5] = Key.Digit5,
        [SDL3.SDL.Keycode.Kp6] = Key.Digit6,
        [SDL3.SDL.Keycode.Kp7] = Key.Digit7,
        [SDL3.SDL.Keycode.Kp8] = Key.Digit8,
        [SDL3.SDL.Keycode.Kp9] = Key.Digit9,
        [SDL3.SDL.Keycode.KpPeriod] = Key.Period,
        [SDL3.SDL.Keycode.KpMinus] = Key.Minus,
        [SDL3.SDL.Keycode.KpDivide] = Key.Slash,
    };

    /// <inheritdoc />
    public Key MapKey(SDL3.SDL.Keycode code)
    {
        uint value = (uint)code;
        if (value is >= (uint)SDL3.SDL.Keycode.A and <= (uint)SDL3.SDL.Keycode.Z)
        {
            return Key.A + (int)(value - (uint)SDL3.SDL.Keycode.A);
        }

        if (value is >= (uint)SDL3.SDL.Keycode.Alpha0 and <= (uint)SDL3.SDL.Keycode.Alpha9)
        {
            return Key.Digit0 + (int)(value - (uint)SDL3.SDL.Keycode.Alpha0);
        }

        if (value is >= (uint)SDL3.SDL.Keycode.F1 and <= (uint)SDL3.SDL.Keycode.F12)
        {
            return Key.F1 + (int)(value - (uint)SDL3.SDL.Keycode.F1);
        }

        if (value is >= (uint)SDL3.SDL.Keycode.F13 and <= (uint)SDL3.SDL.Keycode.F24)
        {
            return Key.F13 + (int)(value - (uint)SDL3.SDL.Keycode.F13);
        }

        return keys.GetValueOrDefault(code, Key.Unknown);
    }

    /// <inheritdoc />
    public ModifierKey MapModifiers(SDL3.SDL.Keymod modifiers)
    {
        ModifierKey result = ModifierKey.None;
        result |= (modifiers & SDL3.SDL.Keymod.Ctrl) != 0 ? ModifierKey.Control : ModifierKey.None;
        result |= (modifiers & SDL3.SDL.Keymod.Shift) != 0 ? ModifierKey.Shift : ModifierKey.None;
        result |= (modifiers & SDL3.SDL.Keymod.Alt) != 0 ? ModifierKey.Alternate : ModifierKey.None;
        result |= (modifiers & SDL3.SDL.Keymod.GUI) != 0 ? ModifierKey.Super : ModifierKey.None;
        return result;
    }

    /// <inheritdoc />
    public ModifierKey MapModifierKey(SDL3.SDL.Keycode code)
        => code switch
        {
            SDL3.SDL.Keycode.LCtrl or SDL3.SDL.Keycode.RCtrl => ModifierKey.Control,
            SDL3.SDL.Keycode.LShift or SDL3.SDL.Keycode.RShift => ModifierKey.Shift,
            SDL3.SDL.Keycode.LAlt or SDL3.SDL.Keycode.RAlt => ModifierKey.Alternate,
            SDL3.SDL.Keycode.LGUI or SDL3.SDL.Keycode.RGUI => ModifierKey.Super,
            _ => ModifierKey.None,
        };
}
