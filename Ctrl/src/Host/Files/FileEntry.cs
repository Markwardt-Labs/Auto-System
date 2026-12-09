namespace Markwardt.ControlScript;

/// <summary>
/// What the file system says about one path.
/// </summary>
internal sealed record FileEntry
{
    /// <summary>
    /// Gets the last path component.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the absolute path.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets whether the path is a regular file (or a link to one).
    /// </summary>
    public required bool IsFile { get; init; }

    /// <summary>
    /// Gets whether the path is a directory (or a link to one).
    /// </summary>
    public required bool IsDirectory { get; init; }

    /// <summary>
    /// Gets whether the path itself is a symbolic link.
    /// </summary>
    public required bool IsSymbolicLink { get; init; }

    /// <summary>
    /// Gets the size in bytes of a file, otherwise zero.
    /// </summary>
    public required long Size { get; init; }

    /// <summary>
    /// Gets the modification time in Unix milliseconds.
    /// </summary>
    public required long Modified { get; init; }
}
