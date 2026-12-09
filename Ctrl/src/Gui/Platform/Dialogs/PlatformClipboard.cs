namespace Markwardt.ControlScript;

/// <summary>
/// The text clipboard of a platform. Calls are quick in-process requests, so they are synchronous.
/// </summary>
internal interface IPlatformClipboard
{
    /// <summary>
    /// Gets a value indicating whether the clipboard holds text.
    /// </summary>
    bool HasText { get; }

    /// <summary>
    /// Reads the clipboard text.
    /// </summary>
    /// <returns>The text, or an empty string when there is none.</returns>
    string Read();

    /// <summary>
    /// Replaces the clipboard text.
    /// </summary>
    /// <param name="text">The text.</param>
    void Write(string text);

    /// <summary>
    /// Empties the clipboard.
    /// </summary>
    void Clear();
}
