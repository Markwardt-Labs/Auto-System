namespace Markwardt.ControlScript;

/// <summary>
/// A clipboard held in memory, used by the offscreen platform.
/// </summary>
internal sealed class MemoryClipboard : IPlatformClipboard
{
    private string text = string.Empty;

    /// <inheritdoc />
    public bool HasText => text.Length > 0;

    /// <inheritdoc />
    public string Read()
        => text;

    /// <inheritdoc />
    public void Write(string text)
        => this.text = text;

    /// <inheritdoc />
    public void Clear()
        => text = string.Empty;
}
