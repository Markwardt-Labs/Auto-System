namespace Markwardt.ControlScript;

/// <summary>
/// The raw text of one desktop entry file.
/// </summary>
/// <param name="Id">The desktop entry id.</param>
/// <param name="Path">The file path.</param>
/// <param name="Text">The file content.</param>
internal sealed record RawDesktopEntry(string Id, string Path, string Text);

/// <summary>
/// Supplies the desktop entry files of the installed applications.
/// </summary>
internal interface IDesktopEntrySource
{
    /// <summary>
    /// Reads every desktop entry file; when the same id exists in several data directories the first directory wins.
    /// </summary>
    /// <returns>The files.</returns>
    IReadOnlyList<RawDesktopEntry> Read();
}

/// <summary>
/// Reads the <c>applications</c> folder of each XDG data directory.
/// </summary>
/// <param name="directories">The data directories, most important first.</param>
internal sealed class DesktopEntryFiles(IReadOnlyList<string> directories) : IDesktopEntrySource
{
    private readonly long maximumBytes = 256 * 1024;

    /// <inheritdoc />
    public IReadOnlyList<RawDesktopEntry> Read()
    {
        Dictionary<string, RawDesktopEntry> entries = new(StringComparer.Ordinal);
        foreach (string directory in directories)
        {
            string applications = Path.Combine(directory, "applications");
            if (!Directory.Exists(applications))
            {
                continue;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(applications, "*.desktop", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4 });
            }
            catch (IOException)
            {
                continue;
            }

            foreach (string file in files)
            {
                string id = Path.GetRelativePath(applications, file).Replace('/', '-');
                if (entries.ContainsKey(id))
                {
                    continue;
                }

                try
                {
                    if (new FileInfo(file).Length <= maximumBytes)
                    {
                        entries[id] = new RawDesktopEntry(id, file, File.ReadAllText(file));
                    }
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                }
            }
        }

        return [.. entries.Values];
    }
}
