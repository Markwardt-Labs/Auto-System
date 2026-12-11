namespace Markwardt.ControlScript;

/// <summary>
/// The base of every value a script can hold. Equality (<see cref="Equals(object?)"/>) is the language's <c>==</c>.
/// </summary>
internal abstract class ScriptValue
{
    /// <summary>
    /// Converts an integer to an <see cref="IntegerValue"/>.
    /// </summary>
    /// <param name="value">The integer.</param>
    public static implicit operator ScriptValue(long value)
        => new IntegerValue(value);

    /// <summary>
    /// Converts a float to a <see cref="NumberValue"/>.
    /// </summary>
    /// <param name="value">The float.</param>
    public static implicit operator ScriptValue(double value)
        => new NumberValue(value);

    /// <summary>
    /// Converts a boolean to a <see cref="ConditionValue"/>.
    /// </summary>
    /// <param name="value">The boolean.</param>
    public static implicit operator ScriptValue(bool value)
        => ConditionValue.Of(value);

    /// <summary>
    /// Converts a string to a <see cref="TextValue"/>, or a <see langword="null" /> string to <see cref="NullValue"/>.
    /// </summary>
    /// <param name="value">The string.</param>
    public static implicit operator ScriptValue(string? value)
        => value is null ? NullValue.Instance : new TextValue(value);

    /// <summary>
    /// Gets the type name returned by <c>TypeOf</c>.
    /// </summary>
    public abstract string TypeName { get; }

    /// <summary>
    /// Gets whether the value is a list, map, set or record (formatted over several lines by <see cref="Dump"/>).
    /// </summary>
    internal virtual bool IsContainer => false;

    private void AppendLabel(StringBuilder builder, string? label)
    {
        if (label is not null)
        {
            builder.Append(label).Append(": ");
        }
    }

    /// <summary>
    /// The text the language's <c>ToString</c> and interpolation give: a string is itself, everything else is its one-line <see cref="Describe"/> form.
    /// </summary>
    /// <returns>The display text.</returns>
    public virtual string ToText()
        => Describe();

    /// <summary>
    /// The one-line dump form: strings are quoted and enumeration members are qualified, so the text reads like a literal.
    /// </summary>
    /// <returns>The one-line description.</returns>
    public string Describe()
    {
        StringBuilder builder = new();
        DescribeInto(builder, new HashSet<ScriptValue>(ReferenceEqualityComparer.Instance));
        return builder.ToString();
    }

    /// <summary>
    /// The multi-line description printed by <c>Dump</c>.
    /// </summary>
    /// <returns>The description.</returns>
    public string Dump()
    {
        StringBuilder builder = new();
        DumpInto(builder, 0, new HashSet<ScriptValue>(ReferenceEqualityComparer.Instance));
        return builder.ToString();
    }

    /// <summary>
    /// Compares with another value using the language's <c>==</c>.
    /// </summary>
    /// <param name="other">The other value.</param>
    /// <returns>Whether the values are equal.</returns>
    public abstract bool ValueEquals(ScriptValue other);

    /// <summary>
    /// Gets a hash code consistent with <see cref="ValueEquals(ScriptValue)"/>.
    /// </summary>
    /// <returns>The hash code.</returns>
    public abstract int ValueHash();

    /// <inheritdoc />
    public sealed override bool Equals(object? obj)
        => obj is ScriptValue other && ValueEquals(other);

    /// <inheritdoc />
    public sealed override int GetHashCode()
        => ValueHash();

    /// <inheritdoc />
    public override string ToString()
        => ToText();

    /// <summary>
    /// Appends the one-line dump form.
    /// </summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="visiting">The containers being described, used to print <c>&lt;cycle&gt;</c> instead of recursing forever.</param>
    internal abstract void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting);

    /// <summary>
    /// Appends the multi-line dump form; scalars and short flat containers use the one-line form.
    /// </summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="indent">The indentation of the line the value starts on.</param>
    /// <param name="visiting">The containers being described.</param>
    internal virtual void DumpInto(StringBuilder builder, int indent, HashSet<ScriptValue> visiting)
        => DescribeInto(builder, visiting);

    /// <summary>
    /// Writes a bracketed list of entries, on one line when short and flat, otherwise one entry per line.
    /// </summary>
    /// <param name="builder">The builder to append to.</param>
    /// <param name="indent">The indentation of the line the value starts on.</param>
    /// <param name="visiting">The containers being described.</param>
    /// <param name="open">The opening text.</param>
    /// <param name="close">The closing text.</param>
    /// <param name="entries">The labeled entries.</param>
    internal void DumpEntries(StringBuilder builder, int indent, HashSet<ScriptValue> visiting, string open, string close, IReadOnlyList<KeyValuePair<string?, ScriptValue>> entries)
    {
        if (!visiting.Add(this))
        {
            builder.Append("<cycle>");
            return;
        }

        try
        {
            StringBuilder inline = new();
            inline.Append(open);
            for (int index = 0; index < entries.Count; index++)
            {
                if (index > 0)
                {
                    inline.Append(", ");
                }

                AppendLabel(inline, entries[index].Key);
                entries[index].Value.DescribeInto(inline, visiting);
            }

            inline.Append(close);

            if (entries.Count == 0 || (inline.Length + indent <= 72 && !entries.Any(entry => entry.Value.IsContainer)))
            {
                builder.Append(inline);
                return;
            }

            builder.Append(open).Append('\n');
            string padding = new(' ', indent + 2);
            for (int index = 0; index < entries.Count; index++)
            {
                builder.Append(padding);
                AppendLabel(builder, entries[index].Key);
                entries[index].Value.DumpInto(builder, indent + 2, visiting);
                builder.Append(index < entries.Count - 1 ? ",\n" : "\n");
            }

            builder.Append(' ', indent).Append(close);
        }
        finally
        {
            visiting.Remove(this);
        }
    }
}
