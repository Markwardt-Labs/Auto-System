namespace Markwardt.ControlScript;

/// <summary>
/// Where a type style was declared, from the weakest to the strongest level of the cascade.
/// </summary>
internal enum SceneStyleScope
{
    /// <summary>Declared in the body of a theme and active while that theme is.</summary>
    Theme,
    /// <summary>Declared at the top level and applying to the whole instance.</summary>
    Application,
    /// <summary>Declared in a window or component body and applying to that subtree.</summary>
    Local,
}
