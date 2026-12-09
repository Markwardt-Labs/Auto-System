namespace Markwardt.ControlScript;

/// <summary>
/// One property of a composed style: where it applies, and the declaration it comes from with the scope its expression is evaluated in.
/// </summary>
internal sealed record StyleRule
{
    /// <summary>
    /// Gets the state block the property is in, or <see langword="null" />.
    /// </summary>
    public required SceneState? State { get; init; }

    /// <summary>
    /// Gets the part block the property is in, or <see langword="null" />.
    /// </summary>
    public required string? Part { get; init; }

    /// <summary>
    /// Gets the property.
    /// </summary>
    public required PropertyItemSyntax Property { get; init; }

    /// <summary>
    /// Gets the scope where the declaring style was written.
    /// </summary>
    public required IScriptScope Scope { get; init; }

    /// <summary>
    /// Gets the name of the declaring style, for error messages.
    /// </summary>
    public required string Owner { get; init; }
}
