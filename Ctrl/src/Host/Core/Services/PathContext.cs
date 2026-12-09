namespace Markwardt.ControlScript;

/// <summary>
/// What the <c>Path</c> functions need to know about the environment of the running instance.
/// </summary>
internal interface IPathContext
{
    /// <summary>
    /// Gets the directory relative paths resolve against.
    /// </summary>
    string WorkingDirectory { get; }

    /// <summary>
    /// Gets the home directory that <c>~</c> expands to.
    /// </summary>
    string HomeDirectory { get; }

    /// <summary>
    /// Resolves symbolic links in the existing part of an absolute path.
    /// </summary>
    /// <param name="absolutePath">A normalized absolute path.</param>
    /// <returns>The path with every existing symbolic link replaced by its target.</returns>
    string ResolveSymbolicLinks(string absolutePath);
}
