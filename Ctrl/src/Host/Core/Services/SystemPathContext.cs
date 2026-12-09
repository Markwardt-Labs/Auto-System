namespace Markwardt.ControlScript;

/// <summary>
/// The path context of the running process: its working directory and the user's home.
/// </summary>
internal sealed class SystemPathContext : IPathContext
{
    /// <inheritdoc />
    public string WorkingDirectory => Environment.CurrentDirectory;

    /// <inheritdoc />
    public string HomeDirectory => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <inheritdoc />
    public string ResolveSymbolicLinks(string absolutePath)
    {
        string[] segments = absolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string current = "/";
        for (int index = 0; index < segments.Length; index++)
        {
            string next = Path.Combine(current, segments[index]);
            FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
            if (!info.Exists)
            {
                return Path.Combine(next, string.Join('/', segments.Skip(index + 1)));
            }

            FileSystemInfo? target = info.ResolveLinkTarget(true);
            current = target?.FullName ?? next;
        }

        return current;
    }
}
