namespace Markwardt.ControlScript;

/// <summary>
/// A type style together with the scope that declared it.
/// </summary>
/// <param name="Scope">The declaring scope.</param>
/// <param name="Style">The style.</param>
internal sealed record SceneScopedStyle(SceneStyleScope Scope, SceneStyle Style);
