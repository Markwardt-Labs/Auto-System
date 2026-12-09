namespace Markwardt.ControlScript;

/// <summary>
/// The rules for data store keys: paths of segments made of letters, digits, <c>.</c>, <c>_</c> or <c>-</c> joined by <c>/</c>, at most 256 characters, never <c>..</c>.
/// </summary>
internal interface IStoreKeys
{
    /// <summary>
    /// Gets the longest key in characters.
    /// </summary>
    int MaximumLength { get; }

    /// <summary>
    /// Gets the largest stored value in bytes of Json text.
    /// </summary>
    int MaximumValueBytes { get; }

    /// <summary>
    /// Checks a complete key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <exception cref="ScriptException">A <c>ValueError</c> saying what is wrong with it.</exception>
    void ValidateKey(string key);

    /// <summary>
    /// Checks a key prefix, which may be empty, end with <c>/</c> or stop in the middle of a segment.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    /// <exception cref="ScriptException">A <c>ValueError</c> saying what is wrong with it.</exception>
    void ValidatePrefix(string prefix);

    /// <summary>
    /// Tells whether a name is usable as a single key segment.
    /// </summary>
    /// <param name="segment">The text.</param>
    /// <returns>Whether it is one valid segment.</returns>
    bool IsSegment(string segment);
}

/// <summary>
/// The default key rules.
/// </summary>
internal sealed class StoreKeys : IStoreKeys
{
    /// <inheritdoc />
    public int MaximumLength { get; } = 256;

    /// <inheritdoc />
    public int MaximumValueBytes { get; } = 1024 * 1024;

    private bool IsAllowed(char character)
        => (character is >= 'a' and <= 'z') || (character is >= 'A' and <= 'Z') || (character is >= '0' and <= '9') || character is '.' or '_' or '-';

    /// <inheritdoc />
    public bool IsSegment(string segment)
        => segment.Length > 0 && segment != ".." && segment.All(IsAllowed);

    /// <inheritdoc />
    public void ValidateKey(string key)
    {
        if (key.Length == 0)
        {
            throw ScriptException.ValueError("A data store key cannot be empty");
        }

        if (key.Length > MaximumLength)
        {
            throw ScriptException.ValueError($"The data store key is {key.Length} characters, more than the maximum of {MaximumLength}");
        }

        foreach (string segment in key.Split('/'))
        {
            if (segment == "..")
            {
                throw ScriptException.ValueError($"The data store key '{key}' contains '..'");
            }

            if (!IsSegment(segment))
            {
                throw ScriptException.ValueError($"The data store key '{key}' must be segments of letters, digits, '.', '_' and '-' joined by '/'");
            }
        }
    }

    /// <inheritdoc />
    public void ValidatePrefix(string prefix)
    {
        if (prefix.Length > MaximumLength)
        {
            throw ScriptException.ValueError($"The data store prefix is longer than {MaximumLength} characters");
        }

        foreach (string segment in prefix.Split('/'))
        {
            if (segment == ".." || !segment.All(IsAllowed))
            {
                throw ScriptException.ValueError($"The data store prefix '{prefix}' must be made of letters, digits, '.', '_', '-' and '/' and never contain '..'");
            }
        }
    }
}
