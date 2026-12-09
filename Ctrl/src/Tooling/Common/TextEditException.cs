namespace Markwardt.ControlScript;

/// <summary>
/// Thrown when a set of text edits cannot be applied because an edit is out of range or two edits overlap.
/// </summary>
/// <param name="message">What is wrong with the edits.</param>
internal sealed class TextEditException(string message) : Exception(message);
