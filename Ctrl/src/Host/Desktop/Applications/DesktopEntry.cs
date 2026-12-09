namespace Markwardt.ControlScript;

/// <summary>
/// An application described by a freedesktop desktop entry.
/// </summary>
internal sealed record DesktopEntry
{
    /// <summary>
    /// Gets the desktop entry id, such as <c>org.gnome.TextEditor.desktop</c>.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the path of the <c>.desktop</c> file.
    /// </summary>
    public string FilePath { get; init; } = string.Empty;

    /// <summary>
    /// Gets the localized name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the localized comment.
    /// </summary>
    public string Comment { get; init; } = string.Empty;

    /// <summary>
    /// Gets the icon name or path.
    /// </summary>
    public string Icon { get; init; } = string.Empty;

    /// <summary>
    /// Gets the <c>Exec</c> value, still unparsed.
    /// </summary>
    public string Exec { get; init; } = string.Empty;

    /// <summary>
    /// Gets the <c>TryExec</c> program, or an empty string.
    /// </summary>
    public string TryExec { get; init; } = string.Empty;

    /// <summary>
    /// Gets the working directory, or an empty string.
    /// </summary>
    public string WorkingDirectory { get; init; } = string.Empty;

    /// <summary>
    /// Gets the window class the application uses, or an empty string.
    /// </summary>
    public string StartupWindowClass { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether the application runs in a terminal.
    /// </summary>
    public bool Terminal { get; init; }

    /// <summary>
    /// Gets whether the entry is hidden from menus.
    /// </summary>
    public bool NoDisplay { get; init; }

    /// <summary>
    /// Gets whether the entry is deleted.
    /// </summary>
    public bool Hidden { get; init; }

    /// <summary>
    /// Gets whether the application is started through D-Bus activation.
    /// </summary>
    public bool DbusActivatable { get; init; }

    /// <summary>
    /// Gets the desktop environments that show the entry, or an empty list for all.
    /// </summary>
    public IReadOnlyList<string> OnlyShowIn { get; init; } = [];

    /// <summary>
    /// Gets the desktop environments that do not show the entry.
    /// </summary>
    public IReadOnlyList<string> NotShowIn { get; init; } = [];
}
