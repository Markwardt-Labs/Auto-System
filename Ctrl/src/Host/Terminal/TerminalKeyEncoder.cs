namespace Markwardt.ControlScript;

/// <summary>
/// Translates a key press into the bytes an xterm compatible terminal sends to its program.
/// </summary>
internal interface ITerminalKeyEncoder
{
    /// <summary>
    /// Encodes a key press.
    /// </summary>
    /// <param name="key">The name of a <c>Key</c> member, or <see langword="null" /> when only text is typed.</param>
    /// <param name="modifiers">The held modifiers.</param>
    /// <param name="text">The text the press produced, or <see langword="null" /> to derive it from the key.</param>
    /// <param name="applicationCursorKeys">Whether the program switched the cursor keys to application mode.</param>
    /// <returns>The bytes to send, empty when the press has no encoding.</returns>
    ReadOnlyMemory<byte> Encode(string? key, TerminalModifiers modifiers, string? text, bool applicationCursorKeys);
}

/// <inheritdoc />
internal sealed class TerminalKeyEncoder : ITerminalKeyEncoder
{
    private readonly string escape = "\u001b";

    private readonly Dictionary<string, char> cursorKeys = new(StringComparer.Ordinal) { ["Up"] = 'A', ["Down"] = 'B', ["Right"] = 'C', ["Left"] = 'D', ["Home"] = 'H', ["End"] = 'F' };

    private readonly Dictionary<string, int> tildeKeys = new(StringComparer.Ordinal) { ["Insert"] = 2, ["Delete"] = 3, ["PageUp"] = 5, ["PageDown"] = 6 };

    private readonly int[] functionCodes = [11, 12, 13, 14, 15, 17, 18, 19, 20, 21, 23, 24];

    private readonly Dictionary<string, (char Plain, char Shifted)> punctuation = new(StringComparer.Ordinal)
    {
        ["Comma"] = (',', '<'),
        ["Period"] = ('.', '>'),
        ["Slash"] = ('/', '?'),
        ["Backslash"] = ('\\', '|'),
        ["Minus"] = ('-', '_'),
        ["Equals"] = ('=', '+'),
        ["Semicolon"] = (';', ':'),
        ["Quote"] = ('\'', '"'),
        ["Backquote"] = ('`', '~'),
        ["BracketLeft"] = ('[', '{'),
        ["BracketRight"] = (']', '}'),
    };

    private readonly string shiftedDigits = ")!@#$%^&*(";

    /// <inheritdoc />
    public ReadOnlyMemory<byte> Encode(string? key, TerminalModifiers modifiers, string? text, bool applicationCursorKeys)
    {
        string? sequence = key is null ? Typed(text, modifiers) : EncodeKey(key, modifiers, text, applicationCursorKeys);
        return sequence is null ? ReadOnlyMemory<byte>.Empty : Encoding.UTF8.GetBytes(sequence);
    }

    private string? EncodeKey(string key, TerminalModifiers modifiers, string? text, bool applicationCursorKeys)
    {
        bool alternate = modifiers.HasFlag(TerminalModifiers.Alternate);
        switch (key)
        {
            case "Enter":
                return Prefixed("\r", alternate);
            case "Tab":
                return modifiers.HasFlag(TerminalModifiers.Shift) ? escape + "[Z" : Prefixed("\t", alternate);
            case "Escape":
                return Prefixed(escape, alternate);
            case "Backspace":
                return Prefixed(modifiers.HasFlag(TerminalModifiers.Control) ? "\b" : "\u007f", alternate);
        }

        if (cursorKeys.TryGetValue(key, out char final))
        {
            return modifiers == TerminalModifiers.None
                ? applicationCursorKeys ? $"{escape}O{final}" : $"{escape}[{final}"
                : $"{escape}[1;{Parameter(modifiers)}{final}";
        }

        if (tildeKeys.TryGetValue(key, out int code))
        {
            return Tilde(code, modifiers);
        }

        if (key.Length is 2 or 3 && key[0] == 'F' && int.TryParse(key.AsSpan(1), CultureInfo.InvariantCulture, out int number) && number is >= 1 and <= 24)
        {
            return Function(number, modifiers);
        }

        return Printable(key, modifiers, text);
    }

    private string Function(int number, TerminalModifiers modifiers)
    {
        TerminalModifiers effective = number > 12 ? modifiers | TerminalModifiers.Shift : modifiers;
        int index = (number - 1) % 12;
        if (index < 4)
        {
            char final = (char)('P' + index);
            return effective == TerminalModifiers.None ? $"{escape}O{final}" : $"{escape}[1;{Parameter(effective)}{final}";
        }

        return Tilde(functionCodes[index], effective);
    }

    private string Tilde(int code, TerminalModifiers modifiers)
        => modifiers == TerminalModifiers.None ? $"{escape}[{code}~" : $"{escape}[{code};{Parameter(modifiers)}~";

    private int Parameter(TerminalModifiers modifiers)
        => 1 + (int)modifiers;

    private string Prefixed(string value, bool alternate)
        => alternate ? escape + value : value;

    private string? Typed(string? text, TerminalModifiers modifiers)
        => string.IsNullOrEmpty(text) ? null : Prefixed(text, modifiers.HasFlag(TerminalModifiers.Alternate));

    private string? Printable(string key, TerminalModifiers modifiers, string? text)
    {
        bool alternate = modifiers.HasFlag(TerminalModifiers.Alternate);
        bool shift = modifiers.HasFlag(TerminalModifiers.Shift);
        char? character = CharacterOf(key, shift);
        if (modifiers.HasFlag(TerminalModifiers.Control) && ControlCode(key) is char control)
        {
            return Prefixed(control.ToString(), alternate);
        }

        if (!string.IsNullOrEmpty(text))
        {
            return Prefixed(text, alternate);
        }

        return character is char value ? Prefixed(value.ToString(), alternate) : null;
    }

    private char? CharacterOf(string key, bool shift)
    {
        if (key.Length == 1 && key[0] is >= 'A' and <= 'Z')
        {
            return shift ? key[0] : char.ToLowerInvariant(key[0]);
        }

        if (key.Length == 6 && key.StartsWith("Digit", StringComparison.Ordinal) && key[5] is >= '0' and <= '9')
        {
            return shift ? shiftedDigits[key[5] - '0'] : key[5];
        }

        if (key == "Space")
        {
            return ' ';
        }

        return punctuation.TryGetValue(key, out (char Plain, char Shifted) pair) ? shift ? pair.Shifted : pair.Plain : null;
    }

    private char? ControlCode(string key)
    {
        if (key.Length == 1 && key[0] is >= 'A' and <= 'Z')
        {
            return (char)(key[0] - 'A' + 1);
        }

        return key switch
        {
            "Space" or "Digit2" or "Backquote" => '\0',
            "BracketLeft" or "Digit3" => '\u001b',
            "Backslash" or "Digit4" => '\u001c',
            "BracketRight" or "Digit5" => '\u001d',
            "Digit6" => '\u001e',
            "Digit7" or "Minus" or "Slash" => '\u001f',
            "Digit8" => '\u007f',
            _ => null,
        };
    }
}
