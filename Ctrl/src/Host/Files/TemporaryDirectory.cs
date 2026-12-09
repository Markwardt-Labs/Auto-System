namespace Markwardt.ControlScript;

/// <summary>
/// A temporary folder that is removed, with everything in it, when the owning instance releases it.
/// </summary>
/// <param name="path">The absolute path of the folder.</param>
internal sealed class TemporaryDirectory(string path) : IAsyncDisposable
{
    /// <summary>
    /// Gets the folder.
    /// </summary>
    public string Path { get; } = path;

    /// <inheritdoc />
    public ValueTask DisposeAsync()
    {
        try
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, true);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }

        return ValueTask.CompletedTask;
    }
}
