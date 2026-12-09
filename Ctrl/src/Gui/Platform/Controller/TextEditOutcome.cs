namespace Markwardt.ControlScript;

/// <summary>
/// The result of giving a key or text to the text editor.
/// </summary>
/// <param name="Handled">True when the editor used the input, so default key handling stops.</param>
/// <param name="Changed">True when the text of the node changed.</param>
internal readonly record struct TextEditOutcome(bool Handled, bool Changed);
