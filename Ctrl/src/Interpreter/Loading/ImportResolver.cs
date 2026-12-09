namespace Markwardt.ControlScript;

/// <summary>
/// Turns the path of an <c>import</c> into the candidate files it can name.
/// </summary>
internal interface IImportResolver
{
    /// <summary>
    /// Lists the files an import path can refer to, best first: relative paths resolve against the importing file, <c>~/</c> against the home directory, <c>lib:Name</c> in the library folder, the <c>.ctrl</c> extension is optional and a directory means its <c>Index.ctrl</c>.
    /// </summary>
    /// <param name="importPath">The path as written.</param>
    /// <param name="importingFile">The absolute path of the importing file.</param>
    /// <param name="libraryDirectory">The folder of <c>lib:</c> imports, or <see langword="null" /> for none.</param>
    /// <param name="cancellation">Cancels the lookup.</param>
    /// <returns>The normalized absolute candidate paths.</returns>
    /// <exception cref="ProgramLoadException">The import uses <c>lib:</c> without a library folder.</exception>
    ValueTask<IReadOnlyList<string>> Candidates(string importPath, string importingFile, string? libraryDirectory, CancellationToken cancellation = default);
}

/// <summary>
/// The default import resolver.
/// </summary>
/// <param name="source">Tells directories from files.</param>
/// <param name="paths">Supplies the home directory.</param>
internal sealed class ImportResolver(IModuleSource source, IPathContext paths) : IImportResolver
{
    /// <inheritdoc />
    public async ValueTask<IReadOnlyList<string>> Candidates(string importPath, string importingFile, string? libraryDirectory, CancellationToken cancellation = default)
    {
        string path;
        if (importPath.StartsWith("lib:", StringComparison.Ordinal))
        {
            path = libraryDirectory is null
                ? throw new ProgramLoadException($"The import \"{importPath}\" needs the shared library folder, which is not configured")
                : Path.Combine(libraryDirectory, importPath[4..]);
        }
        else if (importPath == "~" || importPath.StartsWith("~/", StringComparison.Ordinal))
        {
            path = Path.Combine(paths.HomeDirectory, importPath.TrimStart('~').TrimStart('/'));
        }
        else if (Path.IsPathRooted(importPath))
        {
            path = importPath;
        }
        else
        {
            path = Path.Combine(Path.GetDirectoryName(importingFile) ?? "/", importPath);
        }

        string full = Path.GetFullPath(path);
        if (full.EndsWith(".ctrl", StringComparison.Ordinal))
        {
            return [full];
        }

        List<string> candidates = [full + ".ctrl"];
        if (await source.IsDirectory(full, cancellation))
        {
            candidates.Add(Path.Combine(full, "Index.ctrl"));
        }

        return candidates;
    }
}
