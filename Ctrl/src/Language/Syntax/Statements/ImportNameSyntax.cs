namespace Markwardt.ControlScript;

/// <summary>
/// One name of an `import ... from` list.
/// </summary>
internal sealed record ImportNameSyntax : SyntaxNode
{
    /// <summary>
    /// The name in the imported module.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The local name after `as`.
    /// </summary>
    public string? Alias { get; init; }
}
