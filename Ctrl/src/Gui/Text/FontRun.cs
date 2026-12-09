namespace Markwardt.ControlScript;

/// <summary>
/// A stretch of text drawn with one font.
/// </summary>
/// <param name="Text">The text of the run.</param>
/// <param name="Font">The font the run is drawn with.</param>
/// <param name="Width">The measured width including letter spacing.</param>
internal readonly record struct FontRun(string Text, SKFont Font, double Width);
