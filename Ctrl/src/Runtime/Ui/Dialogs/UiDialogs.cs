namespace Markwardt.ControlScript;

/// <summary>
/// The native dialogs as scripts use them: the platform's file and message dialogs, shown on the UI thread and owned by the window the instance is using, plus a text prompt.
/// </summary>
internal interface IUiDialogs
{
    /// <summary>
    /// Shows a file chooser.
    /// </summary>
    /// <param name="options">The settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The chosen paths, or <see langword="null" /> when cancelled.</returns>
    ValueTask<IReadOnlyList<string>?> OpenFiles(FileDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a save chooser.
    /// </summary>
    /// <param name="options">The settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The chosen path, or <see langword="null" /> when cancelled.</returns>
    ValueTask<string?> SaveFile(FileDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a folder chooser.
    /// </summary>
    /// <param name="options">The settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The chosen folder, or <see langword="null" /> when cancelled.</returns>
    ValueTask<string?> PickFolder(FileDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Shows a message with buttons.
    /// </summary>
    /// <param name="options">The settings.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The pressed button.</returns>
    ValueTask<DialogButton> ShowMessage(MessageDialogOptions options, CancellationToken cancellation = default);

    /// <summary>
    /// Asks for a line of text.
    /// </summary>
    /// <param name="text">The question.</param>
    /// <param name="title">The title, or <see langword="null" />.</param>
    /// <param name="initial">The initial text.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The text, or <see langword="null" /> when cancelled.</returns>
    ValueTask<string?> Prompt(string text, string? title, string initial, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class UiDialogs(IWindowHost host, IWindowRegistry registry, ITitleGuard titles) : IUiDialogs
{
    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>?> OpenFiles(FileDialogOptions options, CancellationToken cancellation = default)
        => await await host.Invoke(() => host.Platform.Dialogs.OpenFiles(options with { Parent = Parent(), Title = Guard(options.Title) }, cancellation), cancellation);

    /// <inheritdoc />
    public async ValueTask<string?> SaveFile(FileDialogOptions options, CancellationToken cancellation = default)
        => await await host.Invoke(() => host.Platform.Dialogs.SaveFile(options with { Parent = Parent(), Title = Guard(options.Title) }, cancellation), cancellation);

    /// <inheritdoc />
    public async ValueTask<string?> PickFolder(FileDialogOptions options, CancellationToken cancellation = default)
        => await await host.Invoke(() => host.Platform.Dialogs.PickFolder(options with { Parent = Parent(), Title = Guard(options.Title) }, cancellation), cancellation);

    /// <inheritdoc />
    public async ValueTask<DialogButton> ShowMessage(MessageDialogOptions options, CancellationToken cancellation = default)
        => await await host.Invoke(() => host.Platform.Dialogs.ShowMessage(options with { Parent = Parent(), Title = Guard(options.Title) }, cancellation), cancellation);

    /// <inheritdoc />
    public async ValueTask<string?> Prompt(string text, string? title, string initial, CancellationToken cancellation = default)
        => await host.Prompt(new PromptOptions { Text = text, Title = Guard(title), Initial = initial, Parent = Parent() }, cancellation);

    private string? Guard(string? title)
        => title is null ? null : titles.Safe(title, "Message");

    private IPlatformWindow? Parent()
        => registry.Current?.Surface?.Platform;
}
