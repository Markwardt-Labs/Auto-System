namespace Markwardt.ControlScript;

/// <summary>
/// The reserved and contextual words of the language.
/// </summary>
internal interface IKeywords
{
    /// <summary>
    /// Tells whether a word is reserved and so never usable as a name.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True when the word is reserved.</returns>
    bool IsReserved(string word);

    /// <summary>
    /// Tells whether a word names a style state block.
    /// </summary>
    /// <param name="word">The word.</param>
    /// <returns>True for `Hover`, `Pressed`, `Focused`, `Disabled` and `Selected`.</returns>
    bool IsStateBlockName(string word);
}

/// <inheritdoc />
internal sealed class Keywords : IKeywords
{
    private readonly HashSet<string> reserved =
    [
        "let", "constant", "state", "derive", "effect", "function", "return", "if", "then", "else", "for", "in", "while",
        "break", "continue", "match", "try", "catch", "finally", "throw", "import", "from", "as", "private", "true", "false",
        "null", "is", "on",
    ];

    private readonly HashSet<string> stateBlockNames = ["Hover", "Pressed", "Focused", "Disabled", "Selected"];

    /// <inheritdoc />
    public bool IsReserved(string word)
        => reserved.Contains(word);

    /// <inheritdoc />
    public bool IsStateBlockName(string word)
        => stateBlockNames.Contains(word);
}
