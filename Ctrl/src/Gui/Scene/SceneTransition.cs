namespace Markwardt.ControlScript;

/// <summary>
/// A style transition (`Transition: 150Milliseconds` or with an easing).
/// </summary>
/// <param name="Milliseconds">The duration in milliseconds.</param>
/// <param name="Easing">The curve.</param>
internal readonly record struct SceneTransition(double Milliseconds, SceneEasing Easing = SceneEasing.EaseOut);
