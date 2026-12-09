namespace Markwardt.ControlScript;

/// <summary>
/// The areas of a title bar, relative to its border box.
/// </summary>
/// <param name="Title">The area of the title text.</param>
/// <param name="Buttons">The area of each window button, left to right.</param>
internal sealed record TitleBarGeometry(SceneRect Title, IReadOnlyList<KeyValuePair<SceneWindowButton, SceneRect>> Buttons);
