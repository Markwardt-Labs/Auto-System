namespace Markwardt.ControlScript;

/// <summary>
/// Matches paths against glob patterns without touching the file system.
/// </summary>
internal interface IGlobMatcher
{
    /// <summary>
    /// Tests a path against a pattern: <c>*</c> and <c>?</c> stay within one folder and <c>**</c> matches any number of folders, including none. A pattern with no <c>/</c> matches the file name at any depth.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="path">The path, with <c>/</c> separators.</param>
    /// <returns>Whether the path matches.</returns>
    bool Matches(string pattern, string path);
}

/// <summary>
/// The default glob matcher.
/// </summary>
internal sealed class GlobMatcher : IGlobMatcher
{
    private readonly ConcurrentDictionary<string, Regex> cache = [];

    /// <inheritdoc />
    public bool Matches(string pattern, string path)
    {
        string subject = path.Replace('\\', '/');
        if (!pattern.Contains('/', StringComparison.Ordinal))
        {
            subject = subject[(subject.TrimEnd('/').LastIndexOf('/') + 1)..].TrimEnd('/');
        }

        return Compile(pattern).IsMatch(subject);
    }

    private Regex Compile(string pattern)
    {
        if (cache.TryGetValue(pattern, out Regex? cached))
        {
            return cached;
        }

        StringBuilder builder = new("^");
        for (int index = 0; index < pattern.Length; index++)
        {
            char character = pattern[index];
            if (character == '*' && index + 1 < pattern.Length && pattern[index + 1] == '*')
            {
                bool followedBySlash = index + 2 < pattern.Length && pattern[index + 2] == '/';
                builder.Append(followedBySlash ? "(?:.*/)?" : ".*");
                index += followedBySlash ? 2 : 1;
            }
            else if (character == '*')
            {
                builder.Append("[^/]*");
            }
            else if (character == '?')
            {
                builder.Append("[^/]");
            }
            else
            {
                builder.Append(Regex.Escape(character.ToString()));
            }
        }

        return cache.GetOrAdd(pattern, new Regex(builder.Append('$').ToString(), RegexOptions.CultureInvariant | RegexOptions.Singleline, TimeSpan.FromSeconds(2)));
    }
}
