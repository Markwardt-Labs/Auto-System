namespace Markwardt.ControlScript;

/// <summary>
/// An `item(...)` or `cell(...)` template.
/// </summary>
internal sealed record TemplateSyntax : NodeItemSyntax
{
    /// <summary>
    /// Item or cell.
    /// </summary>
    public required TemplateKind Kind { get; init; }

    /// <summary>
    /// The template parameters.
    /// </summary>
    public required IReadOnlyList<ParameterSyntax> Parameters { get; init; }

    /// <summary>
    /// The nodes of the template.
    /// </summary>
    public required NodeBlockSyntax Block { get; init; }
}
