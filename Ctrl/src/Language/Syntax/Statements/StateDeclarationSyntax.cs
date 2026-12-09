namespace Markwardt.ControlScript;

/// <summary>
/// A reactive `state` declaration.
/// </summary>
internal sealed record StateDeclarationSyntax : StatementSyntax
{
    /// <summary>
    /// The state name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The annotation, if written.
    /// </summary>
    public TypeSyntax? Type { get; init; }

    /// <summary>
    /// The initial value.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }

    /// <summary>
    /// True when followed by `persisted`.
    /// </summary>
    public bool IsPersisted { get; init; }

    /// <summary>
    /// The machine data store key after `shared`, or null when the state is not shared.
    /// </summary>
    public string? SharedKey { get; init; }

    /// <summary>
    /// The old name after `formerly`.
    /// </summary>
    public string? FormerName { get; init; }

    /// <summary>
    /// True when followed by `secret`.
    /// </summary>
    public bool IsSecret { get; init; }

    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The doc comment lines attached to the declaration.
    /// </summary>
    public string? Documentation { get; init; }
}
