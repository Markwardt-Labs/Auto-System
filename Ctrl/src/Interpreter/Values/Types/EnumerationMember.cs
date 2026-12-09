namespace Markwardt.ControlScript;

/// <summary>
/// A member of an enumeration: the only values of that enumeration's type, compared by identity.
/// </summary>
/// <param name="type">The enumeration.</param>
/// <param name="name">The member name.</param>
/// <param name="value">The member value: an integer, float or string.</param>
/// <param name="position">The zero-based declaration position.</param>
internal sealed class EnumerationMember(EnumerationType type, string name, ScriptValue value, int position) : ScriptValue
{
    /// <summary>
    /// Gets the enumeration the member belongs to.
    /// </summary>
    public EnumerationType Type { get; } = type;

    /// <summary>
    /// Gets the member name.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets the member value.
    /// </summary>
    public ScriptValue Value { get; } = value;

    /// <summary>
    /// Gets the declaration position.
    /// </summary>
    public int Position { get; } = position;

    /// <inheritdoc />
    public override string TypeName => Type.Name;

    /// <inheritdoc />
    public override string ToText()
        => Name;

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => ReferenceEquals(this, other);

    /// <inheritdoc />
    public override int ValueHash()
        => RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
        => builder.Append(Type.Name).Append('.').Append(Name);
}

/// <summary>
/// Key style rewriting for members of the built-in <c>KeyStyle</c> enumeration.
/// </summary>
internal static class KeyStyleExtensions
{
    private static void Flush(List<string> words, StringBuilder current)
    {
        if (current.Length > 0)
        {
            words.Add(current.ToString());
            current.Clear();
        }
    }

    extension(EnumerationMember style)
    {
        /// <summary>
        /// Rewrites a record field name or map key in this key style.
        /// </summary>
        /// <param name="key">The key as written.</param>
        /// <returns>The rewritten key.</returns>
        public string RewriteKey(string key)
        {
            if (style.Name == "AsWritten")
            {
                return key;
            }

            List<string> words = [];
            StringBuilder current = new();
            for (int index = 0; index < key.Length; index++)
            {
                char character = key[index];
                if (character is '_' or '-' or ' ')
                {
                    Flush(words, current);
                    continue;
                }

                bool boundary = current.Length > 0 && char.IsUpper(character) && (char.IsLower(key[index - 1]) || (index + 1 < key.Length && char.IsLower(key[index + 1]) && char.IsUpper(key[index - 1])));
                if (boundary)
                {
                    Flush(words, current);
                }

                current.Append(character);
            }

            Flush(words, current);
            return style.Name switch
            {
                "SnakeCase" => string.Join('_', words.Select(word => word.ToLowerInvariant())),
                "KebabCase" => string.Join('-', words.Select(word => word.ToLowerInvariant())),
                "LowerCamelCase" => string.Concat(words.Select((word, position) => position == 0 ? word.ToLowerInvariant() : char.ToUpperInvariant(word[0]) + word[1..].ToLowerInvariant())),
                _ => key,
            };
        }
    }
}
