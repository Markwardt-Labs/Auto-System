namespace Markwardt.ControlScript;

/// <summary>
/// The path context of the running instance: its working directory, the user's home and real symbolic link resolution. Give this to the core <c>Path</c> library so relative paths resolve per instance.
/// </summary>
/// <param name="accessor">Finds the running instance.</param>
/// <param name="folders">The runtime folders, for the home directory.</param>
internal sealed class InstancePathContext(IInstanceContextAccessor accessor, IRuntimeFolders folders) : IPathContext
{
    private readonly SystemPathContext resolver = new();

    /// <inheritdoc />
    public string WorkingDirectory => accessor.Current.WorkingDirectory;

    /// <inheritdoc />
    public string HomeDirectory => folders.HomeDirectory;

    /// <inheritdoc />
    public string ResolveSymbolicLinks(string absolutePath)
        => resolver.ResolveSymbolicLinks(absolutePath);
}
