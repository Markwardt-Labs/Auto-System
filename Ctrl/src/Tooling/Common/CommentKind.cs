namespace Markwardt.ControlScript;

/// <summary>
/// The kinds of comment.
/// </summary>
internal enum CommentKind
{
    /// <summary>
    /// A <c>//</c> comment.
    /// </summary>
    Line,

    /// <summary>
    /// A <c>///</c> documentation comment.
    /// </summary>
    Documentation,

    /// <summary>
    /// A <c>/* */</c> comment, possibly nested and spanning lines.
    /// </summary>
    Block,

    /// <summary>
    /// The <c>#!</c> first line.
    /// </summary>
    Shebang,
}
