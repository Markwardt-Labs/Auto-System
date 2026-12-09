namespace Markwardt.ControlScript;

/// <summary>
/// Lists the script files below a folder, which is how the tools find the files that import another file.
/// </summary>
internal interface IScriptCatalog
{
    /// <summary>
    /// Lists the <c>.ctrl</c> files below a folder, recursively, in path order.
    /// </summary>
    /// <param name="directory">The absolute folder.</param>
    /// <param name="cancellation">Cancels the listing.</param>
    /// <returns>The absolute paths of the files.</returns>
    ValueTask<IReadOnlyList<string>> List(string directory, CancellationToken cancellation = default);

    /// <summary>
    /// Finds the folder to search for importers of a file: the nearest ancestor that holds a <c>.git</c> folder. Without one,
    /// the highest folder reached by going up from the file for as long as the parent folder itself holds scripts, so that a
    /// library kept in a subfolder finds the scripts beside it. The home folder, the temporary folder and the filesystem
    /// root are never searched this way, because searching them could mean reading a whole disk.
    /// </summary>
    /// <param name="file">The absolute path of the file.</param>
    /// <returns>The absolute folder.</returns>
    string Root(string file);
}

/// <inheritdoc />
internal sealed class ScriptCatalog : IScriptCatalog
{
    /// <inheritdoc />
    public ValueTask<IReadOnlyList<string>> List(string directory, CancellationToken cancellation = default)
        => ValueTask.FromResult<IReadOnlyList<string>>(Directory.Exists(directory)
            ? [.. Directory.EnumerateFiles(directory, "*.ctrl", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System }).Order(StringComparer.Ordinal)]
            : []);

    /// <inheritdoc />
    public string Root(string file)
    {
        string? folder = Path.GetDirectoryName(Path.GetFullPath(file));
        for (string? current = folder; current is not null; current = Path.GetDirectoryName(current))
        {
            if (Directory.Exists(Path.Combine(current, ".git")))
            {
                return current;
            }
        }

        string[] limits = [Path.TrimEndingDirectorySeparator(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)), Path.TrimEndingDirectorySeparator(Path.GetTempPath()), "/"];
        string root = folder ?? "/";
        while (Path.GetDirectoryName(root) is { } parent && !limits.Contains(parent) && HoldsScripts(parent))
        {
            root = parent;
        }

        return root;
    }

    private bool HoldsScripts(string directory)
        => Directory.EnumerateFiles(directory, "*.ctrl", new EnumerationOptions { IgnoreInaccessible = true }).Any();
}
