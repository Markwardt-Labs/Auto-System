namespace Markwardt.ControlScript;

/// <summary>
/// The measured popup of a menu: its size and the row of every item, relative to the popup's top left.
/// </summary>
/// <param name="Size">The popup size.</param>
/// <param name="Rows">The items with their rows.</param>
internal sealed record MenuPopupGeometry(SceneSize Size, IReadOnlyList<KeyValuePair<SceneNode, SceneRect>> Rows);
