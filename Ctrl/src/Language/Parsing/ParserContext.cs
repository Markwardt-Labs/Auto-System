namespace Markwardt.ControlScript;

/// <summary>
/// The nesting facts of the parser that change inside brackets.
/// </summary>
internal sealed record ParserContext
{
    /// <summary>
    /// The depth of the newline skipping that applies inside a parenthesized group or an index.
    /// </summary>
    public required int NewlineSkip { get; init; }

    /// <summary>
    /// The depth of header expressions, in which an unparenthesized lambda is not recognized.
    /// </summary>
    public required int HeaderDepth { get; init; }

    /// <summary>
    /// True directly inside an index, where a range may omit its end.
    /// </summary>
    public required bool OpenEnd { get; init; }
}
