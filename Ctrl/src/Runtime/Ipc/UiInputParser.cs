namespace Markwardt.ControlScript;

/// <summary>
/// Turns the words of <c>ctrl input</c> into a synthetic input action.
/// </summary>
internal interface IUiInputParser
{
    /// <summary>
    /// Parses an action.
    /// </summary>
    /// <param name="action">The action word: <c>click</c>, <c>doubleclick</c>, <c>rightclick</c>, <c>hover</c>, <c>type</c>, <c>key</c>, <c>scroll</c>, <c>select</c> or <c>set</c>.</param>
    /// <param name="arguments">The words after the action.</param>
    /// <returns>The action.</returns>
    /// <exception cref="IpcException">The action or its arguments are invalid.</exception>
    UiInputAction Parse(string action, IReadOnlyList<string> arguments);
}

/// <inheritdoc />
internal sealed class UiInputParser : IUiInputParser
{
    /// <inheritdoc />
    public UiInputAction Parse(string action, IReadOnlyList<string> arguments)
        => action.ToLowerInvariant() switch
        {
            "click" => Pointer(UiInputKind.Click, arguments),
            "doubleclick" => Pointer(UiInputKind.DoubleClick, arguments),
            "rightclick" => Pointer(UiInputKind.RightClick, arguments),
            "hover" => Pointer(UiInputKind.Hover, arguments),
            "type" => Counted(arguments, 2, "type <target> <text>", words => new UiInputAction { Kind = UiInputKind.Type, Target = words[0], Text = words[1] }),
            "key" => Key(arguments),
            "scroll" => Counted(arguments, 3, "scroll <target> <dx> <dy>", words => new UiInputAction { Kind = UiInputKind.Scroll, Target = words[0], DeltaX = Number(words[1]), DeltaY = Number(words[2]) }),
            "select" => Counted(arguments, 2, "select <target> <displayed text>", words => new UiInputAction { Kind = UiInputKind.Select, Target = words[0], Text = words[1] }),
            "set" => Counted(arguments, 2, "set <target> <value as JSON>", words => new UiInputAction { Kind = UiInputKind.SetValue, Target = words[0], Text = JsonValueText(words[1]) }),
            _ => throw Invalid($"Unknown input action '{action}'. Actions: click, doubleclick, rightclick, hover, type, key, scroll, select, set"),
        };

    private IpcException Invalid(string message)
        => new(IpcErrorCode.InvalidParams, message, "ValueError");

    private UiInputAction Pointer(UiInputKind kind, IReadOnlyList<string> arguments)
        => Counted(arguments, 1, $"{kind.ToString().ToLowerInvariant()} <target>", words => new UiInputAction { Kind = kind, Target = words[0] });

    private UiInputAction Counted(IReadOnlyList<string> arguments, int count, string usage, Func<IReadOnlyList<string>, UiInputAction> build)
        => arguments.Count == count ? build(arguments) : throw Invalid($"Usage: ctrl input <instance> {usage}");

    private UiInputAction Key(IReadOnlyList<string> arguments)
    {
        if (arguments.Count == 0)
        {
            throw Invalid("Usage: ctrl input <instance> key <Key> [<Modifier>...]");
        }

        if (!Enum.TryParse(arguments[0], true, out Key key) || !Enum.IsDefined(key))
        {
            throw Invalid($"'{arguments[0]}' is not a Key member");
        }

        ModifierKey modifiers = ModifierKey.None;
        foreach (string word in arguments.Skip(1))
        {
            string name = word.ToLowerInvariant() switch
            {
                "ctrl" => "Control",
                "alt" => "Alternate",
                _ => word,
            };
            if (!Enum.TryParse(name, true, out ModifierKey modifier) || modifier == ModifierKey.None || !Enum.IsDefined(modifier))
            {
                throw Invalid($"'{word}' is not a ModifierKey member (Control, Shift, Alternate, Super)");
            }

            modifiers |= modifier;
        }

        return new UiInputAction { Kind = UiInputKind.Key, Key = key, Modifiers = modifiers };
    }

    private double Number(string text)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) ? number : throw Invalid($"'{text}' is not a number");

    private string JsonValueText(string text)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            return document.RootElement.ValueKind == JsonValueKind.String ? document.RootElement.GetString()! : text;
        }
        catch (JsonException)
        {
            throw Invalid($"'{text}' is not valid JSON");
        }
    }
}
