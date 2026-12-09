namespace Markwardt.ControlScript;

/// <summary>
/// Maps <c>Key</c>, <c>ModifierKey</c> and <c>MouseButton</c> members to the names the compositor's control socket accepts.
/// </summary>
internal interface ICompositorKeys
{
    /// <summary>
    /// Gets the compositor name of a key: a name it knows, or the Linux input event code as a number.
    /// </summary>
    /// <param name="key">The <c>Key</c> member name, such as <c>S</c>, <c>Digit1</c> or <c>PageUp</c>.</param>
    /// <returns>The compositor key name.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for a key the compositor cannot press.</exception>
    string Key(string key);

    /// <summary>
    /// Gets the compositor name of a modifier for hotkey grabs.
    /// </summary>
    /// <param name="modifier">The <c>ModifierKey</c> member name.</param>
    /// <returns>The name: <c>Shift</c>, <c>Control</c>, <c>Alt</c> or <c>Super</c>.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for an unknown modifier.</exception>
    string Grab(string modifier);

    /// <summary>
    /// Gets the compositor key name that presses a modifier.
    /// </summary>
    /// <param name="modifier">The <c>ModifierKey</c> member name.</param>
    /// <returns>The key name, such as <c>ctrl</c>.</returns>
    /// <exception cref="ScriptException">A <c>ValueError</c> for an unknown modifier.</exception>
    string Press(string modifier);

    /// <summary>
    /// Gets the compositor name of a pointer button.
    /// </summary>
    /// <param name="button">The <c>MouseButton</c> member name.</param>
    /// <returns>The lowercase name.</returns>
    string Button(string button);
}

/// <inheritdoc />
internal sealed class CompositorKeys : ICompositorKeys
{
    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal)
    {
        ["Left"] = "left",
        ["Right"] = "right",
        ["Up"] = "up",
        ["Down"] = "down",
        ["Enter"] = "enter",
        ["Tab"] = "tab",
        ["Escape"] = "escape",
        ["Space"] = "space",
        ["Backspace"] = "backspace",
        ["Home"] = "102",
        ["End"] = "107",
        ["PageUp"] = "104",
        ["PageDown"] = "109",
        ["Insert"] = "110",
        ["Delete"] = "111",
        ["Comma"] = "51",
        ["Period"] = "52",
        ["Slash"] = "53",
        ["Backslash"] = "43",
        ["Minus"] = "12",
        ["Equals"] = "13",
        ["Semicolon"] = "39",
        ["Quote"] = "40",
        ["Backquote"] = "41",
        ["BracketLeft"] = "26",
        ["BracketRight"] = "27",
    };

    /// <inheritdoc />
    public string Key(string key)
    {
        if (names.TryGetValue(key, out string? known))
        {
            return known;
        }

        if (key.Length == 1 && char.IsAsciiLetterUpper(key[0]))
        {
            return key.ToLowerInvariant();
        }

        if (key.StartsWith("Digit", StringComparison.Ordinal) && key.Length == 6)
        {
            return key[5].ToString();
        }

        if (key.Length is 2 or 3 && key[0] == 'F' && int.TryParse(key[1..], NumberStyles.None, CultureInfo.InvariantCulture, out int number))
        {
            if (number is >= 1 and <= 12)
            {
                return key.ToLowerInvariant();
            }

            if (number is >= 13 and <= 24)
            {
                return (183 + number - 13).ToString(CultureInfo.InvariantCulture);
            }
        }

        throw ScriptException.ValueError($"The compositor cannot press the key {key}");
    }

    /// <inheritdoc />
    public string Grab(string modifier)
        => modifier switch
        {
            "Shift" => "Shift",
            "Control" => "Control",
            "Alternate" => "Alt",
            "Super" => "Super",
            _ => throw ScriptException.ValueError($"Unknown modifier {modifier}"),
        };

    /// <inheritdoc />
    public string Press(string modifier)
        => modifier switch
        {
            "Shift" => "shift",
            "Control" => "ctrl",
            "Alternate" => "alt",
            "Super" => "super",
            _ => throw ScriptException.ValueError($"Unknown modifier {modifier}"),
        };

    /// <inheritdoc />
    public string Button(string button)
        => button.ToLowerInvariant();
}
