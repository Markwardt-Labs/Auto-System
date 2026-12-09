namespace Markwardt.ControlScript;

/// <summary>
/// A `window` entity.
/// </summary>
internal sealed record WindowSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The window name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The parameters.
    /// </summary>
    public IReadOnlyList<ParameterSyntax> Parameters { get; init; } = [];

    /// <summary>
    /// True when declared `hidden`.
    /// </summary>
    public bool IsHidden { get; init; }

    /// <summary>
    /// The body items.
    /// </summary>
    public IReadOnlyList<NodeItemSyntax> Items { get; init; } = [];

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
