namespace Markwardt.ControlScript;

/// <summary>
/// The style definitions declared at the top level of an instance, which apply to every window.
/// </summary>
internal sealed class SceneStyleSheet
{
    /// <summary>
    /// Gets the top-level type styles in declaration order, later ones winning.
    /// </summary>
    public IList<SceneStyle> TypeStyles { get; } = new List<SceneStyle>();
}
