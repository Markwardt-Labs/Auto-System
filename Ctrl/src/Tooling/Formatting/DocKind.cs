namespace Markwardt.ControlScript;

/// <summary>
/// The kinds of node in a layout document.
/// </summary>
internal enum DocKind
{
    /// <summary>
    /// Literal text without line breaks.
    /// </summary>
    Text,

    /// <summary>
    /// A space when its group is flat, otherwise a line break.
    /// </summary>
    Line,

    /// <summary>
    /// Nothing when its group is flat, otherwise a line break.
    /// </summary>
    SoftLine,

    /// <summary>
    /// A sequence of documents.
    /// </summary>
    Concat,

    /// <summary>
    /// Documents that are printed flat when they fit on the line and broken otherwise.
    /// </summary>
    Group,

    /// <summary>
    /// Two layouts of the same content: the standard one, and one that keeps the start of the content on the line and lets only its last part break.
    /// </summary>
    Choice,

    /// <summary>
    /// Documents whose line breaks are indented one level deeper.
    /// </summary>
    Indent,
}
