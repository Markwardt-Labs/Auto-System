namespace Markwardt.ControlScript;

/// <summary>
/// What the source of a component says about its root.
/// </summary>
internal sealed record ComponentRoot
{
    /// <summary>
    /// Gets the classification of a component that can never have a single root: it draws several nodes, or none.
    /// </summary>
    public static ComponentRoot Never { get; } = new() { Shape = ComponentRootShape.Never };

    /// <summary>
    /// Gets the classification of a component whose number of roots is only known while it runs.
    /// </summary>
    public static ComponentRoot Varying { get; } = new() { Shape = ComponentRootShape.Varying };

    /// <summary>
    /// Gets how many root nodes the component has.
    /// </summary>
    public required ComponentRootShape Shape { get; init; }

    /// <summary>
    /// Gets the name of the built-in widget at a fixed root, or <see langword="null" />.
    /// </summary>
    public string? Widget { get; init; }
}
