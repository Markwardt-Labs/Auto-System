namespace Markwardt.ControlScript;

/// <summary>
/// A style state block that can become active on a node.
/// </summary>
internal enum SceneState
{
    /// <summary>Hover.</summary>
    Hover,
    /// <summary>Pressed.</summary>
    Pressed,
    /// <summary>Focused.</summary>
    Focused,
    /// <summary>Disabled.</summary>
    Disabled,
    /// <summary>Selected.</summary>
    Selected,
}
