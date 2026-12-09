namespace Markwardt.ControlScript;

/// <summary>
/// The text clipboard as scripts use it, reached on the UI thread.
/// </summary>
internal interface IUiClipboard
{
    /// <summary>
    /// Reads the clipboard text.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>The text, empty when there is none.</returns>
    ValueTask<string> Read(CancellationToken cancellation = default);

    /// <summary>
    /// Replaces the clipboard text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when it is written.</returns>
    ValueTask Write(string text, CancellationToken cancellation = default);

    /// <summary>
    /// Empties the clipboard.
    /// </summary>
    /// <param name="cancellation">Cancels the call.</param>
    /// <returns>A task completing when it is empty.</returns>
    ValueTask Clear(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class UiClipboard(IWindowHost host) : IUiClipboard
{
    /// <inheritdoc />
    public ValueTask<string> Read(CancellationToken cancellation = default)
        => host.Invoke(() => host.Platform.Clipboard.Read(), cancellation);

    /// <inheritdoc />
    public ValueTask Write(string text, CancellationToken cancellation = default)
        => host.Invoke(() => host.Platform.Clipboard.Write(text), cancellation);

    /// <inheritdoc />
    public ValueTask Clear(CancellationToken cancellation = default)
        => host.Invoke(() => host.Platform.Clipboard.Clear(), cancellation);
}
