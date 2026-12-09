namespace Markwardt.ControlScript;

/// <summary>
/// Settings shared by every painter during one render.
/// </summary>
/// <param name="Theme">The active theme, for the colors of widget chrome.</param>
/// <param name="TimeMilliseconds">The animation clock used for spinners and indeterminate progress bars.</param>
internal sealed record ScenePaintContext(SceneTheme Theme, double TimeMilliseconds);
