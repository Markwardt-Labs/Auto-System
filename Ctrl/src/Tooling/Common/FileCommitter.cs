#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tooling runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Writes the results of a multi-file edit so that either every file is replaced or none is.
/// </summary>
internal interface IFileCommitter
{
    /// <summary>
    /// Writes new texts over existing files. A file keeps its mode, so an executable script stays one, and a link stays a link to the rewritten file.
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
            foreach ((string named, string text) in files)
            {
                string path = File.ResolveLinkTarget(named, true)?.FullName ?? named;
                originals[path] = await File.ReadAllBytesAsync(path, cancellation);
                string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
                await File.WriteAllTextAsync(temporary, text, new UTF8Encoding(false), cancellation);
                staged[path] = temporary;
                File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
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
