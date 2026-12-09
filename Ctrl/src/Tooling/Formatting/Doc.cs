namespace Markwardt.ControlScript;

/// <summary>
/// A node of the layout document that the formatter builds for a construct and the printer lays out within the line limit.
/// </summary>
internal sealed class Doc
{
    /// <summary>
    /// Creates a document node.
    /// </summary>
    /// <param name="kind">The kind of node.</param>
    /// <param name="text">The text, for text nodes.</param>
    /// <param name="children">The child documents.</param>
    /// <param name="forceBreak">Whether a group must be printed broken.</param>
    public Doc(DocKind kind, string text = "", IReadOnlyList<Doc>? children = null, bool forceBreak = false)
    {
        Kind = kind;
        Text = text;
        Children = children ?? [];
        ForceBreak = forceBreak;
    }

    /// <summary>
    /// Gets the kind of node.
    /// </summary>
    public DocKind Kind { get; }

    /// <summary>
    /// Gets the text of a text node.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets the child documents.
    /// </summary>
    public IReadOnlyList<Doc> Children { get; }

    /// <summary>
    /// Gets a value indicating whether a group must be printed broken, which also breaks the groups around it.
    /// </summary>
    public bool ForceBreak { get; }
}
