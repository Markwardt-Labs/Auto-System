namespace Markwardt.ControlScript;

/// <summary>
/// A color stop of a gradient.
/// </summary>
/// <param name="Position">The position from 0 to 1.</param>
/// <param name="Color">The color at the position.</param>
internal readonly record struct SceneGradientStop(double Position, SceneColor Color);
