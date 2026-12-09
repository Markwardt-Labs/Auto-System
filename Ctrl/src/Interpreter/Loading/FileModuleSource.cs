namespace Markwardt.ControlScript;

/// <summary>
/// Reads module files. The loader reads every module exactly once through it.
/// </summary>
internal interface IModuleSource
{
    /// <summary>
    /// Reads the bytes of a file.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The bytes, or <see langword="null" /> when the path is not a readable file.</returns>
    ValueTask<ReadOnlyMemory<byte>?> Read(string path, CancellationToken cancellation = default);

    /// <summary>
    /// Tells whether a path is a directory.
    /// </summary>
    /// <param name="path">The absolute path.</param>
    /// <param name="cancellation">Cancels the check.</param>
    /// <returns>Whether the directory exists.</returns>
    ValueTask<bool> IsDirectory(string path, CancellationToken cancellation = default);
}

/// <summary>
/// The module source backed by the file system.
/// </summary>
internal sealed class FileModuleSource : IModuleSource
{
    /// <inheritdoc />
    public async ValueTask<ReadOnlyMemory<byte>?> Read(string path, CancellationToken cancellation = default)
    {
        try
        {
            return await File.ReadAllBytesAsync(path, cancellation);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> IsDirectory(string path, CancellationToken cancellation = default)
        => ValueTask.FromResult(Directory.Exists(path));
}
