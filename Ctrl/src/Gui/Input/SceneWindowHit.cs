namespace Markwardt.ControlScript;

/// <summary>
/// The result of testing a point against the window chrome of an undecorated window.
/// </summary>
internal sealed record SceneWindowHit
{
    /// <summary>
    /// Gets what the point means.
    /// </summary>
    public required SceneWindowHitKind Kind { get; init; }

    /// <summary>
    /// Gets the deepest node under the point, the title bar for a button or drag region, or null outside the window and on the resize border.
    /// </summary>
    public SceneNode? Node { get; init; }

    /// <summary>
    /// Gets the window button, for <see cref="SceneWindowHitKind.Button" />.
    /// </summary>
    public SceneWindowButton? Button { get; init; }

    /// <summary>
    /// Gets the edge, for <see cref="SceneWindowHitKind.Resize" />.
    /// </summary>
    public SceneResizeEdge? Edge { get; init; }
}
