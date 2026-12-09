namespace Markwardt.ControlScript;

/// <summary>
/// Maps <c>Key</c> and <c>ModifierKey</c> members to the names X11 tools and libraries use.
/// </summary>
internal interface IDesktopKeys
{
    /// <summary>
    /// Gets the X keysym name of a <c>Key</c> member.
    /// </summary>
    /// <param name="key">The member name, such as <c>S</c>, <c>Digit1</c> or <c>PageUp</c>.</param>
    /// <returns>The keysym name, such as <c>s</c>, <c>1</c> or <c>Prior</c>.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for a key without a keysym.</exception>
    string Keysym(string key);

    /// <summary>
    /// Gets the <c>xdotool</c> name of a <c>ModifierKey</c> member.
    /// </summary>
    /// <param name="modifier">The member name.</param>
    /// <returns>The name, such as <c>ctrl</c>.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for an unknown modifier.</exception>
    string Modifier(string modifier);

    /// <summary>
    /// Gets the X11 modifier mask bit of a <c>ModifierKey</c> member.
    /// </summary>
    /// <param name="modifier">The member name.</param>
    /// <returns>The mask bit.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for an unknown modifier.</exception>
    uint Mask(string modifier);

    /// <summary>
    /// Builds the <c>xdotool key</c> chord of a key with modifiers.
    /// </summary>
    /// <param name="key">The key member name.</param>
    /// <param name="modifiers">The modifier member names.</param>
    /// <returns>The chord, such as <c>ctrl+shift+s</c>.</returns>
    string Chord(string key, IReadOnlyList<string> modifiers);
}

/// <inheritdoc />
internal sealed class DesktopKeys : IDesktopKeys
{
    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal)
    {
        ["PageUp"] = "Prior",
        ["PageDown"] = "Next",
        ["Backspace"] = "BackSpace",
        ["Enter"] = "Return",
        ["Space"] = "space",
        ["Comma"] = "comma",
        ["Period"] = "period",
        ["Slash"] = "slash",
        ["Backslash"] = "backslash",
        ["Minus"] = "minus",
        ["Equals"] = "equal",
        ["Semicolon"] = "semicolon",
        ["Quote"] = "apostrophe",
        ["Backquote"] = "grave",
        ["BracketLeft"] = "bracketleft",
        ["BracketRight"] = "bracketright",
        ["Left"] = "Left",
        ["Right"] = "Right",
        ["Up"] = "Up",
        ["Down"] = "Down",
        ["Home"] = "Home",
        ["End"] = "End",
        ["Insert"] = "Insert",
        ["Delete"] = "Delete",
        ["Tab"] = "Tab",
        ["Escape"] = "Escape",
    };

    private readonly Dictionary<string, (string Name, uint Mask)> modifiers = new(StringComparer.Ordinal)
    {
        ["Control"] = ("ctrl", 4),
        ["Shift"] = ("shift", 1),
        ["Alternate"] = ("alt", 8),
        ["Super"] = ("super", 64),
    };

    /// <inheritdoc />
    public string Keysym(string key)
    {
        if (names.TryGetValue(key, out string? name))
        {
            return name;
        }

        if (key.Length == 1 && char.IsAsciiLetterUpper(key[0]))
        {
            return key.ToLowerInvariant();
        }

        if (key.Length == 6 && key.StartsWith("Digit", StringComparison.Ordinal) && char.IsAsciiDigit(key[5]))
        {
            return key[5].ToString();
        }

        if (key.Length is 2 or 3 && key[0] == 'F' && int.TryParse(key.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int number) && number is >= 1 and <= 24)
        {
            return key;
        }

        throw ScriptException.ValueError($"The key '{key}' has no X11 key name");
    }

    /// <inheritdoc />
    public string Modifier(string modifier)
        => modifiers.TryGetValue(modifier, out (string Name, uint Mask) found) ? found.Name : throw ScriptException.ValueError($"Unknown modifier '{modifier}'");

    /// <inheritdoc />
    public uint Mask(string modifier)
        => modifiers.TryGetValue(modifier, out (string Name, uint Mask) found) ? found.Mask : throw ScriptException.ValueError($"Unknown modifier '{modifier}'");

    /// <inheritdoc />
    public string Chord(string key, IReadOnlyList<string> modifiers)
        => string.Join('+', modifiers.Select(Modifier).Distinct(StringComparer.Ordinal).Append(Keysym(key)));
}
