namespace Markwardt.ControlScript;

/// <summary>
/// The identity of a component a node is the root of.
/// </summary>
internal sealed record SceneComponent
{
    /// <summary>
    /// Gets the declared name of the component.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the path of the module that declares it, or null when it is not known.
    /// </summary>
    public string? Module { get; init; }
}
