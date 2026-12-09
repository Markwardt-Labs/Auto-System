namespace Markwardt.ControlScript;

/// <summary>
/// The settings of a native message dialog.
/// </summary>
internal sealed record MessageDialogOptions
{
    /// <summary>
    /// Gets the message text.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the title, or null for the default.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Gets the buttons from left to right. The first one is the default and the last <see cref="DialogButton.Cancel" />, <see cref="DialogButton.No" /> or <see cref="DialogButton.Close" /> answers the Escape key.
    /// </summary>
    public IReadOnlyList<DialogButton> Buttons { get; init; } = [DialogButton.Okay];

    /// <summary>
    /// Gets a value indicating whether the dialog shows an error icon.
    /// </summary>
    public bool IsError { get; init; }

    /// <summary>
    /// Gets the window the dialog belongs to, or null.
    /// </summary>
    public IPlatformWindow? Parent { get; init; }
}
