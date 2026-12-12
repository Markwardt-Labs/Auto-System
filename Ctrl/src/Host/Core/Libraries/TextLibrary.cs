namespace Markwardt.ControlScript;

/// <summary>
/// The methods and properties of <c>Text</c>.
/// </summary>
/// <param name="operations">The value operations.</param>
internal sealed class TextLibrary(IValueOperations operations) : IBuiltinLibrary
{
    private readonly string type = "Text";

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        registry.Property(type, "Length", "The number of Unicode scalar values.", value => ((TextValue)value).Length);
        registry.MethodSlot(type, "ToUpperCase()", "Case conversion (invariant culture).", arguments => new TextValue(Text(arguments).ToUpperInvariant()));
        registry.MethodSlot(type, "ToLowerCase()", "Case conversion (invariant culture).", arguments => new TextValue(Text(arguments).ToLowerInvariant()));
        registry.MethodSlot(type, "Trim()", "Removes leading and trailing whitespace.", arguments => new TextValue(Text(arguments).Trim()));
        registry.MethodSlot(type, "TrimStart()", "Removes leading whitespace.", arguments => new TextValue(Text(arguments).TrimStart()));
        registry.MethodSlot(type, "TrimEnd()", "Removes trailing whitespace.", arguments => new TextValue(Text(arguments).TrimEnd()));
        registry.Method(type, "Split(separator = null, limit = null)", "Splits into a list; a null separator splits on runs of whitespace without empty parts.", Split);
        registry.MethodSlot(type, "SplitArguments()", "Splits like a shell would, honoring quotes and backslashes.", arguments => ListValue.Of(SplitArguments(Text(arguments)).Select(item => (ScriptValue)new TextValue(item))));
        registry.Method(type, "Lines()", "Splits on line endings, dropping one trailing empty line.", Lines);
        registry.MethodSlot(type, "Characters()", "List of one-scalar texts.", arguments => ListValue.Of(arguments.Self<TextValue>().Scalars().Select(item => (ScriptValue)new TextValue(item))));
        registry.MethodSlot(type, "StartsWith(part)", "Tests the start.", arguments => Text(arguments).StartsWith(arguments.Text(0), StringComparison.Ordinal));
        registry.MethodSlot(type, "EndsWith(part)", "Tests the end.", arguments => Text(arguments).EndsWith(arguments.Text(0), StringComparison.Ordinal));
        registry.MethodSlot(type, "Contains(part)", "Tests for a part.", arguments => Text(arguments).Contains(arguments.Text(0), StringComparison.Ordinal));
        registry.MethodSlot(type, "IndexOf(part, start = 0)", "Index of the first occurrence at or after start, or -1.", IndexOf);
        registry.Method(type, "Replace(old, new, count = null)", "Replaces all occurrences, or the first count.", Replace);
        registry.Method(type, "Repeat(count)", "Repeats the text.", Repeat);
        registry.MethodSlot(type, "PadStart(width, character = \" \")", "Pads at the start to the width in scalar values.", arguments => Pad(arguments, true));
        registry.MethodSlot(type, "PadEnd(width, character = \" \")", "Pads at the end to the width in scalar values.", arguments => Pad(arguments, false));
        registry.MethodSlot(type, "ToInteger(fallback?)", "Converts to an integer.", arguments => operations.ToInteger(arguments.Receiver, arguments.IsProvided(0) ? arguments[0] : null));
        registry.MethodSlot(type, "ToNumber(fallback?)", "Converts to a number.", arguments => operations.ToNumber(arguments.Receiver, arguments.IsProvided(0) ? arguments[0] : null));
        registry.MethodSlot(type, "ToBytes()", "The UTF-8 encoding as Bytes.", arguments => new BytesValue(Encoding.UTF8.GetBytes(Text(arguments))));
        registry.TransientMethods(type, ["ToUpperCase", "ToLowerCase", "Trim", "TrimStart", "TrimEnd", "Split", "Lines", "StartsWith", "EndsWith", "Contains", "IndexOf", "Replace", "Repeat", "PadStart", "PadEnd", "ToInteger", "ToNumber"]);
    }

    private string Text(BoundArguments arguments)
        => arguments.Self<TextValue>().Text;

    private ScriptValue Split(BoundArguments arguments)
    {
        string text = Text(arguments);
        long? limit = arguments.OptionalInteger(1);
        if (limit is < 0)
        {
            throw ScriptException.ValueError("A split limit cannot be negative");
        }

        int count = (int)Math.Min(limit ?? int.MaxValue, int.MaxValue);
        string[] parts;
        if (arguments.IsNull(0))
        {
            parts = count == int.MaxValue ? text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries) : text.Split((char[]?)null, count, StringSplitOptions.RemoveEmptyEntries);
        }
        else
        {
            string separator = arguments.Text(0);
            if (separator.Length == 0)
            {
                throw ScriptException.ValueError("A split separator cannot be empty");
            }

            parts = text.Split(separator, count, StringSplitOptions.None);
        }

        return ListValue.Of(parts.Select(part => (ScriptValue)new TextValue(part)));
    }

    private ScriptValue Lines(BoundArguments arguments)
    {
        List<string> lines = [.. Text(arguments).Split('\n').Select(line => line.EndsWith('\r') ? line[..^1] : line)];
        if (lines.Count > 0 && lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return ListValue.Of(lines.Select(line => (ScriptValue)new TextValue(line)));
    }

    private Slot IndexOf(BoundArguments arguments)
    {
        TextValue self = arguments.Self<TextValue>();
        long start = Math.Clamp(arguments.Integer(1), 0, self.Length);
        int found = self.Text.IndexOf(arguments.Text(0), self.ToOffset((int)start), StringComparison.Ordinal);
        return found < 0 ? -1 : self.ToScalarIndex(found);
    }

    private ScriptValue Replace(BoundArguments arguments)
    {
        string text = Text(arguments);
        string old = arguments.Text(0);
        string replacement = arguments.Text(1);
        if (old.Length == 0)
        {
            throw ScriptException.ValueError("The text to replace cannot be empty");
        }

        long? count = arguments.OptionalInteger(2);
        if (count is null)
        {
            return new TextValue(text.Replace(old, replacement, StringComparison.Ordinal));
        }

        StringBuilder builder = new();
        int position = 0;
        for (long done = 0; done < count; done++)
        {
            int found = text.IndexOf(old, position, StringComparison.Ordinal);
            if (found < 0)
            {
                break;
            }

            builder.Append(text, position, found - position).Append(replacement);
            position = found + old.Length;
        }

        return new TextValue(builder.Append(text, position, text.Length - position).ToString());
    }

    private ScriptValue Repeat(BoundArguments arguments)
    {
        string text = Text(arguments);
        long count = arguments.Integer(0);
        if (count < 0 || (text.Length * count) > 100_000_000)
        {
            throw ScriptException.ValueError($"Cannot repeat a string {count} times");
        }

        return new TextValue(new StringBuilder(text.Length * (int)count).Insert(0, text, (int)count).ToString());
    }

    private ScriptValue Pad(BoundArguments arguments, bool atStart)
    {
        TextValue self = arguments.Self<TextValue>();
        long width = arguments.Integer(0);
        TextValue character = arguments.As<TextValue>(1);
        if (character.Length != 1)
        {
            throw ScriptException.ValueError("The padding must be one character");
        }

        long missing = width - self.Length;
        if (missing <= 0)
        {
            return self;
        }

        if (missing > 100_000_000)
        {
            throw ScriptException.ValueError("The padding width is too large");
        }

        string padding = new StringBuilder().Insert(0, character.Text, (int)missing).ToString();
        return new TextValue(atStart ? padding + self.Text : self.Text + padding);
    }

    private List<string> SplitArguments(string text)
    {
        List<string> result = [];
        StringBuilder current = new();
        bool inWord = false;
        for (int index = 0; index < text.Length; index++)
        {
            char character = text[index];
            if (char.IsWhiteSpace(character))
            {
                if (inWord)
                {
                    result.Add(current.ToString());
                    current.Clear();
                    inWord = false;
                }

                continue;
            }

            inWord = true;
            if (character == '\\')
            {
                if (index + 1 < text.Length)
                {
                    current.Append(text[++index]);
                }
            }
            else if (character == '\'')
            {
                int close = text.IndexOf('\'', index + 1);
                if (close < 0)
                {
                    throw ScriptException.ValueError("A single quote is not closed");
                }

                current.Append(text, index + 1, close - index - 1);
                index = close;
            }
            else if (character == '"')
            {
                index++;
                while (index < text.Length && text[index] != '"')
                {
                    if (text[index] == '\\' && index + 1 < text.Length && text[index + 1] is '"' or '\\' or '$' or '`')
                    {
                        index++;
                    }

                    current.Append(text[index++]);
                }

                if (index >= text.Length)
                {
                    throw ScriptException.ValueError("A double quote is not closed");
                }
            }
            else
            {
                current.Append(character);
            }
        }

        if (inWord)
        {
            result.Add(current.ToString());
        }

        return result;
    }
}
