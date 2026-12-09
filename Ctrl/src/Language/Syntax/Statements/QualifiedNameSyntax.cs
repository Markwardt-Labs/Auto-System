namespace Markwardt.ControlScript;

/// <summary>
/// A reference to a declaration by a plain or module-qualified name, such as a base after `extends`.
/// </summary>
internal sealed record QualifiedNameSyntax : SyntaxNode
{
    /// <summary>
    /// The dotted text (`Rounded` or `Kit.Wide`). Its dots touch both names, so the span covers exactly this text.
    /// </summary>
    public required string Name { get; init; }
}
