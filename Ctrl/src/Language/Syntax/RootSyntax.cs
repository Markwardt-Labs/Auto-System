namespace Markwardt.ControlScript;

/// <summary>
/// The base of the root of a parsed source text.
/// </summary>
internal abstract record RootSyntax : SyntaxNode
{
    /// <summary>
    /// The mode the source was parsed in.
    /// </summary>
    public required ParseMode Mode { get; init; }
}
