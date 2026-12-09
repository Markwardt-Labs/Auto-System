namespace Markwardt.ControlScript;

/// <summary>
/// Builds layout documents.
/// </summary>
internal interface IDocBuilder
{
    /// <summary>
    /// Creates a text node.
    /// </summary>
    /// <param name="text">The text, without line breaks.</param>
    /// <returns>The document.</returns>
    Doc Text(string text);

    /// <summary>
    /// Creates a space that becomes a line break when its group breaks.
    /// </summary>
    /// <returns>The document.</returns>
    Doc Line();

    /// <summary>
    /// Creates an empty node that becomes a line break when its group breaks.
    /// </summary>
    /// <returns>The document.</returns>
    Doc SoftLine();

    /// <summary>
    /// Concatenates documents.
    /// </summary>
    /// <param name="parts">The documents.</param>
    /// <returns>The document.</returns>
    Doc Concat(params IEnumerable<Doc> parts);

    /// <summary>
    /// Groups documents so they are printed flat when they fit.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <param name="forceBreak">Whether the group must be printed broken.</param>
    /// <returns>The document.</returns>
    Doc Group(Doc content, bool forceBreak = false);

    /// <summary>
    /// Offers two layouts of the same content. The standard one is used when it fits flat. Otherwise the hugging one is used when everything before its first possible line break fits on the line, and else the standard one is used broken.
    /// </summary>
    /// <param name="standard">The standard layout.</param>
    /// <param name="hugging">The layout that keeps the start of the content on the line.</param>
    /// <returns>The document.</returns>
    Doc Choice(Doc standard, Doc hugging);

    /// <summary>
    /// Indents the line breaks inside a document by one level.
    /// </summary>
    /// <param name="content">The content.</param>
    /// <returns>The document.</returns>
    Doc Indent(Doc content);

    /// <summary>
    /// Joins documents with a separator.
    /// </summary>
    /// <param name="separator">The separator.</param>
    /// <param name="parts">The documents.</param>
    /// <returns>The document.</returns>
    Doc Join(Doc separator, IEnumerable<Doc> parts);
}

/// <inheritdoc />
internal sealed class DocBuilder : IDocBuilder
{
    private readonly Doc line = new(DocKind.Line);
    private readonly Doc softLine = new(DocKind.SoftLine);

    /// <inheritdoc />
    public Doc Text(string text)
        => new(DocKind.Text, text);

    /// <inheritdoc />
    public Doc Line()
        => line;

    /// <inheritdoc />
    public Doc SoftLine()
        => softLine;

    /// <inheritdoc />
    public Doc Concat(params IEnumerable<Doc> parts)
        => new(DocKind.Concat, children: [.. parts]);

    /// <inheritdoc />
    public Doc Group(Doc content, bool forceBreak = false)
        => new(DocKind.Group, children: [content], forceBreak: forceBreak);

    /// <inheritdoc />
    public Doc Choice(Doc standard, Doc hugging)
        => new(DocKind.Choice, children: [standard, hugging]);

    /// <inheritdoc />
    public Doc Indent(Doc content)
        => new(DocKind.Indent, children: [content]);

    /// <inheritdoc />
    public Doc Join(Doc separator, IEnumerable<Doc> parts)
    {
        List<Doc> result = [];
        foreach (Doc part in parts)
        {
            if (result.Count > 0)
            {
                result.Add(separator);
            }

            result.Add(part);
        }

        return Concat(result);
    }
}
