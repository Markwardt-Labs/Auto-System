namespace Markwardt.ControlScript;

/// <summary>
/// The settings of an open, save or folder dialog.
/// </summary>
internal sealed record FileDialogOptions
{
    /// <summary>
    /// Gets the dialog title, or null for the default.
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Gets a value indicating whether an open dialog accepts several files.
    /// </summary>
    public bool AllowMultiple { get; init; }

    /// <summary>
    /// Gets the file type filters.
    /// </summary>
    public IReadOnlyList<FileDialogFilter> Filters { get; init; } = [];

    /// <summary>
    /// Gets the directory the dialog starts in, or null.
    /// </summary>
    public string? StartDirectory { get; init; }

    /// <summary>
    /// Gets the suggested file name of a save dialog, or null.
    /// </summary>
    public string? FileName { get; init; }

    /// <summary>
    /// Gets the window the dialog belongs to, or null.
    /// </summary>
    public IPlatformWindow? Parent { get; init; }
}
