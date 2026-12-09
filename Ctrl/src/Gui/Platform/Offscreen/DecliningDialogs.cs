namespace Markwardt.ControlScript;

/// <summary>
/// Dialogs that nobody answers: file choosers are cancelled and messages return their first button. The offscreen platform uses it until a provider is set.
/// </summary>
internal sealed class DecliningDialogs : IPlatformDialogs
{
    /// <inheritdoc />
    public Task<IReadOnlyList<string>?> OpenFiles(FileDialogOptions options, CancellationToken cancellation = default)
        => Task.FromResult<IReadOnlyList<string>?>(null);

    /// <inheritdoc />
    public Task<string?> SaveFile(FileDialogOptions options, CancellationToken cancellation = default)
        => Task.FromResult<string?>(null);

    /// <inheritdoc />
    public Task<string?> PickFolder(FileDialogOptions options, CancellationToken cancellation = default)
        => Task.FromResult<string?>(null);

    /// <inheritdoc />
    public Task<DialogButton> ShowMessage(MessageDialogOptions options, CancellationToken cancellation = default)
        => Task.FromResult(options.Buttons.Count > 0 ? options.Buttons[0] : DialogButton.Okay);
}
