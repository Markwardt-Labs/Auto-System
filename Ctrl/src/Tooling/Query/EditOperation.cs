namespace Markwardt.ControlScript;

/// <summary>
/// One structural edit of a file.
/// </summary>
internal sealed record EditOperation
{
    /// <summary>
    /// Gets what to do.
    /// </summary>
    public required EditKind Kind { get; init; }

    /// <summary>
    /// Gets the target: a top-level name or node path, or for <see cref="EditKind.Set" /> a path ending in the property name such as <c>MainWindow.Title</c>.
    /// </summary>
    public required string Target { get; init; }

    /// <summary>
    /// Gets the new text, or for <see cref="EditKind.Set" /> the expression. Not used by <see cref="EditKind.Delete" />.
    /// </summary>
    public string? Text { get; init; }
}
