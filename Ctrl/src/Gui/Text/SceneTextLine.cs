namespace Markwardt.ControlScript;

/// <summary>
/// One laid-out line of text.
/// </summary>
/// <param name="Text">The text of the line without the line break.</param>
/// <param name="Width">The measured width.</param>
internal readonly record struct SceneTextLine(string Text, double Width);
