namespace Markwardt.ControlScript;

/// <summary>
/// The system text clipboard through SDL.
/// </summary>
internal sealed class SdlClipboard : IPlatformClipboard
{
    /// <inheritdoc />
    public bool HasText => SDL3.SDL.HasClipboardText();

    /// <inheritdoc />
    public string Read()
        => SDL3.SDL.GetClipboardText() ?? string.Empty;

    /// <inheritdoc />
    public void Write(string text)
        => SDL3.SDL.SetClipboardText(text);

    /// <inheritdoc />
    public void Clear()
        => SDL3.SDL.ClearClipboardData();
}
