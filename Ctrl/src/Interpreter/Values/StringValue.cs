namespace Markwardt.ControlScript;

/// <summary>
/// Immutable text. <see cref="Length"/>, indexing and slicing count Unicode scalar values, not UTF-16 units.
/// </summary>
/// <param name="text">The text.</param>
internal sealed class StringValue(string text) : ScriptValue
{
    /// <summary>
    /// The empty string.
    /// </summary>
    public static readonly StringValue Empty = new(string.Empty);

    /// <summary>
    /// Quotes text as a script string literal.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The literal.</returns>
    public static string Quote(string text)
    {
        StringBuilder builder = new(text.Length + 2);
        builder.Append('"');
        foreach (char character in text)
        {
            switch (character)
            {
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '{':
                    builder.Append("\\{");
                    break;
                case '}':
                    builder.Append("\\}");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                case '\0':
                    builder.Append("\\0");
                    break;
                default:
                    if (char.IsControl(character))
                    {
                        builder.Append("\\u{").Append(((int)character).ToString("X", CultureInfo.InvariantCulture)).Append('}');
                    }
                    else
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        return builder.Append('"').ToString();
    }

    private int[]? starts;
    private bool measured;

    /// <summary>
    /// Gets the text.
    /// </summary>
    public string Text { get; } = text;

    /// <summary>
    /// Gets the number of Unicode scalar values.
    /// </summary>
    public int Length
    {
        get
        {
            Measure();
            return starts is null ? Text.Length : starts.Length - 1;
        }
    }

    /// <inheritdoc />
    public override string TypeName => "String";

    /// <summary>
    /// Converts a scalar index to a UTF-16 offset.
    /// </summary>
    /// <param name="scalarIndex">An index from 0 to <see cref="Length"/>.</param>
    /// <returns>The offset into <see cref="Text"/>.</returns>
    public int ToOffset(int scalarIndex)
    {
        Measure();
        return starts is null ? scalarIndex : starts[scalarIndex];
    }

    /// <summary>
    /// Converts a UTF-16 offset to a scalar index.
    /// </summary>
    /// <param name="offset">An offset into <see cref="Text"/>.</param>
    /// <returns>The scalar index.</returns>
    public int ToScalarIndex(int offset)
    {
        Measure();
        if (starts is null)
        {
            return offset;
        }

        int found = Array.BinarySearch(starts, offset);
        return found >= 0 ? found : ~found;
    }

    /// <summary>
    /// Gets the substring from a scalar range.
    /// </summary>
    /// <param name="start">The first scalar index.</param>
    /// <param name="count">The number of scalars.</param>
    /// <returns>The text.</returns>
    public string Slice(int start, int count)
        => Text[ToOffset(start)..ToOffset(start + count)];

    /// <summary>
    /// Gets the scalars as one-scalar strings.
    /// </summary>
    /// <returns>The scalars in order.</returns>
    public IEnumerable<string> Scalars()
    {
        int length = Length;
        for (int index = 0; index < length; index++)
        {
            yield return Slice(index, 1);
        }
    }

    /// <inheritdoc />
    public override string ToText()
        => Text;

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is StringValue value && string.Equals(value.Text, Text, StringComparison.Ordinal);

    /// <inheritdoc />
    public override int ValueHash()
        => string.GetHashCode(Text, StringComparison.Ordinal);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(Quote(Text));

    private void Measure()
    {
        if (measured)
        {
            return;
        }

        measured = true;
        bool hasPair = false;
        for (int index = 0; index < Text.Length - 1; index++)
        {
            if (char.IsHighSurrogate(Text[index]) && char.IsLowSurrogate(Text[index + 1]))
            {
                hasPair = true;
                break;
            }
        }

        if (!hasPair)
        {
            return;
        }

        List<int> offsets = [];
        for (int index = 0; index < Text.Length; index++)
        {
            offsets.Add(index);
            if (char.IsHighSurrogate(Text[index]) && index + 1 < Text.Length && char.IsLowSurrogate(Text[index + 1]))
            {
                index++;
            }
        }

        offsets.Add(Text.Length);
        starts = [.. offsets];
    }
}
