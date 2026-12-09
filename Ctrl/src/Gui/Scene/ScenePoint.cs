namespace Markwardt.ControlScript;

/// <summary>
/// A point in logical pixels.
/// </summary>
/// <param name="X">The horizontal coordinate.</param>
/// <param name="Y">The vertical coordinate.</param>
internal readonly record struct ScenePoint(double X, double Y);
