namespace Markwardt.ControlScript;

/// <summary>
/// A segment whose nodes never change.
/// </summary>
/// <param name="nodes">The nodes.</param>
internal sealed class StaticSegment(IReadOnlyList<SceneNode> nodes) : ChildSegment
{
    /// <inheritdoc />
    public override IReadOnlyList<SceneNode> Nodes { get; } = nodes;
}
