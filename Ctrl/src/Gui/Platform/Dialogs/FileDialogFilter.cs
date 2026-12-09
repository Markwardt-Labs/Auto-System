namespace Markwardt.ControlScript;

/// <summary>
/// A file type filter of a file dialog (<c>FileFilter(name, patterns)</c> of the language).
/// </summary>
internal sealed record FileDialogFilter
{
    /// <summary>
    /// Gets the display name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the patterns such as <c>*.png</c> or <c>png</c>.
    /// </summary>
    public required IReadOnlyList<string> Patterns { get; init; }
}
