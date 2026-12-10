namespace Markwardt.AutoSystem.Rescue;

/// <summary>Lists the files of a folder of scripts.</summary>
internal interface IScriptTree
{
    /// <summary>Lists the files below a folder as paths relative to it, leaving out hidden ones and links.</summary>
    /// <param name="root">The folder; one that does not exist has no files.</param>
    IReadOnlyList<string> Files(string root);
}

/// <inheritdoc />
internal sealed class ScriptTree : IScriptTree
{
    /// <inheritdoc />
    public IReadOnlyList<string> Files(string root)
    {
        if (!Directory.Exists(root))
        {
            return [];
        }

        EnumerationOptions options = new() { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.ReparsePoint };
        return [.. Directory.EnumerateFiles(root, "*", options).Select(file => Path.GetRelativePath(root, file)).Order(StringComparer.Ordinal)];
    }
}
