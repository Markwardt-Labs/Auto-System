namespace Markwardt.ControlScript;

/// <summary>
/// Writes the results of a multi-file edit so that either every file is replaced or none is.
/// </summary>
internal interface IFileCommitter
{
    /// <summary>
    /// Writes new texts over existing files.
    /// </summary>
    /// <param name="files">The new text of each file, by absolute path.</param>
    /// <param name="cancellation">Cancels the writing.</param>
    /// <returns>A task that completes when every file has been replaced.</returns>
    /// <exception cref="IOException">A file could not be written. Files already replaced are restored first.</exception>
    ValueTask Commit(IReadOnlyDictionary<string, string> files, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class FileCommitter : IFileCommitter
{
    /// <inheritdoc />
    public async ValueTask Commit(IReadOnlyDictionary<string, string> files, CancellationToken cancellation = default)
    {
        Dictionary<string, string> staged = [];
        Dictionary<string, byte[]> originals = [];
        try
        {
            foreach ((string path, string text) in files)
            {
                originals[path] = await File.ReadAllBytesAsync(path, cancellation);
                string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
                await File.WriteAllTextAsync(temporary, text, new UTF8Encoding(false), cancellation);
                staged[path] = temporary;
            }
        }
        catch
        {
            foreach (string temporary in staged.Values)
            {
                File.Delete(temporary);
            }

            throw;
        }

        List<string> replaced = [];
        try
        {
            foreach ((string path, string temporary) in staged)
            {
                File.Move(temporary, path, true);
                replaced.Add(path);
            }
        }
        catch
        {
            foreach (string path in replaced)
            {
                await File.WriteAllBytesAsync(path, originals[path], cancellation);
            }

            foreach (string temporary in staged.Values.Where(File.Exists))
            {
                File.Delete(temporary);
            }

            throw;
        }
    }
}
