namespace Markwardt.ControlScript;

/// <summary>
/// Native file and message dialogs of a platform.
/// </summary>
internal interface IPlatformDialogs
{
    /// <summary>
    /// Shows a file chooser.
    /// </summary>
    /// <param name="options">The dialog settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The chosen paths, or null when the user cancelled.</returns>
    Task<IReadOnlyList<string>?> OpenFiles(FileDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a save chooser.
    /// </summary>
    /// <param name="options">The dialog settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The chosen path, or null when the user cancelled.</returns>
    Task<string?> SaveFile(FileDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a folder chooser.
    /// </summary>
    /// <param name="options">The dialog settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The chosen folder, or null when the user cancelled.</returns>
    Task<string?> PickFolder(FileDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a message with buttons.
    /// </summary>
    /// <param name="options">The dialog settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The button the user pressed.</returns>
    Task<DialogButton> ShowMessage(MessageDialogOptions options, CancellationToken cancellation = default);
}
