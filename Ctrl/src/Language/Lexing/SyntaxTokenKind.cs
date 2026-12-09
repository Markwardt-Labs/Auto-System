namespace Markwardt.ControlScript;

/// <summary>
/// The kind of a lexical token.
/// </summary>
internal enum SyntaxTokenKind
{
    /// <summary>
    /// An identifier or keyword.
    /// </summary>
    Name,

    /// <summary>
    /// An integer literal.
    /// </summary>
    Integer,

    /// <summary>
    /// A floating point literal.
    /// </summary>
    Float,

    /// <summary>
    /// A number directly followed by a duration unit.
    /// </summary>
    Duration,

    /// <summary>
    /// A number directly followed by a percent sign.
    /// </summary>
    Percent,

    /// <summary>
    /// A color literal.
    /// </summary>
    Color,

    /// <summary>
    /// A string literal, plain or multi-line, with escapes and interpolation.
    /// </summary>
    String,

    /// <summary>
    /// A raw string literal.
    /// </summary>
    RawString,

    /// <summary>
    /// A command literal.
    /// </summary>
    Command,

    /// <summary>
    /// An operator or punctuation token.
    /// </summary>
    Operator,

    /// <summary>
    /// The end of a logical line.
    /// </summary>
    NewLine,

    /// <summary>
    /// An increase of indentation that opens a block.
    /// </summary>
    Indent,

    /// <summary>
    /// A decrease of indentation that closes a block.
    /// </summary>
    Dedent,

    /// <summary>
    /// The end of the input, or the closing brace of a string interpolation.
    /// </summary>
    EndOfFile,
}
