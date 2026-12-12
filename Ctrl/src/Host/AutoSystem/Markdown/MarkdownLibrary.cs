namespace Markwardt.ControlScript;

/// <summary>
/// The <c>Markdown</c> namespace: Markdown text as a tree of plain Maps and Lists that a script renders with its own components.
/// </summary>
/// <param name="parser">Reads the Markdown.</param>
/// <param name="json">Converts the tree to script values.</param>
internal sealed class MarkdownLibrary(IMarkdownParser parser, IJsonFormat json) : IBuiltinLibrary
{
    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
        => registry.FunctionSlot("Markdown", "Parse(text)", "Reads Markdown into a List of block Maps. Every block has a kind: heading (level, inlines), paragraph (inlines), code (language, text), quote (blocks), list (ordered, start, items: a List of block Lists), table (header: a List of inline Lists, alignments of left, center, right or null, rows: Lists of inline Lists) and rule. Inlines are Maps with a kind: text (text), strong, emphasis and strike (children), code (text), link (url, children), image (url, text) and break. Bare web addresses become links.", arguments => json.Parse(parser.Parse(arguments.Text(0)).ToJsonString()));
}
