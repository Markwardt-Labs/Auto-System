namespace Markwardt.ControlScript;

/// <summary>
/// The pure <c>Path</c> functions (they work on text and never read the file system, except for resolving links in <c>Within</c>).
/// </summary>
/// <param name="context">The working and home directories.</param>
/// <param name="glob">The glob matcher.</param>
internal sealed class PathLibrary(IPathContext context, IGlobMatcher glob) : IBuiltinLibrary
{
    private string Combine(IEnumerable<string> parts)
    {
        string result = string.Empty;
        foreach (string part in parts.Where(part => part.Length > 0))
        {
            result = part.StartsWith('/') || result.Length == 0 ? part : result.TrimEnd('/') + "/" + part;
        }

        return result;
    }

    private string DirectoryOf(string path)
    {
        string trimmed = path.Length > 1 ? path.TrimEnd('/') : path;
        int slash = trimmed.LastIndexOf('/');
        return slash < 0 ? string.Empty : slash == 0 ? "/" : trimmed[..slash];
    }

    private string FileNameOf(string path)
        => path.TrimEnd('/')[(path.TrimEnd('/').LastIndexOf('/') + 1)..];

    private string ExtensionOf(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        return dot > 0 ? fileName[dot..] : string.Empty;
    }

    private string Absolute(string path, string baseDirectory)
    {
        string full = Path.GetFullPath(path, baseDirectory);
        return full.Length > 1 ? full.TrimEnd('/') : full;
    }

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        string owner = "Path";
        registry.FunctionSlot(owner, "Combine(...parts)", "Joins with /; an absolute part replaces everything before it.", arguments => Combine(arguments.As<ListValue>(0).Items.Select(part => part is TextValue text ? text.Text : throw ScriptException.TypeError($"A path part must be Text but is {part.TypeName}"))));
        registry.FunctionSlot(owner, "Directory(path)", "The directory part.", arguments => DirectoryOf(arguments.Text(0)));
        registry.FunctionSlot(owner, "FileName(path)", "The file name.", arguments => FileNameOf(arguments.Text(0)));
        registry.FunctionSlot(owner, "Stem(path)", "The file name without its extension.", arguments =>
        {
            string name = FileNameOf(arguments.Text(0));
            return name[..(name.Length - ExtensionOf(name).Length)];
        });
        registry.FunctionSlot(owner, "Extension(path)", "The extension including the dot, or an empty string.", arguments => ExtensionOf(FileNameOf(arguments.Text(0))));
        registry.FunctionSlot(owner, "Absolute(path)", "The normalized absolute path.", arguments => Absolute(arguments.Text(0), context.WorkingDirectory));
        registry.FunctionSlot(owner, "Relative(path, base)", "The path relative to a base, without a ./ prefix.", arguments =>
            Path.GetRelativePath(Absolute(arguments.Text(1), context.WorkingDirectory), Absolute(arguments.Text(0), context.WorkingDirectory)));
        registry.FunctionSlot(owner, "Matches(pattern, path)", "Whether a path matches a pattern without touching the file system.", arguments => glob.Matches(arguments.Text(0), arguments.Text(1)));
        registry.FunctionSlot(owner, "Expand(path)", "Expands a leading ~.", arguments => Expand(arguments.Text(0)));
        registry.FunctionSlot(owner, "Within(base, path)", "The absolute path, or ValueError when it is outside the base once .. and symbolic links are resolved.", arguments =>
        {
            string root = context.ResolveSymbolicLinks(Absolute(arguments.Text(0), context.WorkingDirectory));
            string target = context.ResolveSymbolicLinks(Absolute(arguments.Text(1), root));
            bool inside = target == root || target.StartsWith(root.TrimEnd('/') + "/", StringComparison.Ordinal) || root == "/";
            return inside ? target : throw ScriptException.ValueError($"'{arguments.Text(1)}' is outside '{arguments.Text(0)}'");
        });
    }

    private string Expand(string path)
        => path == "~" ? context.HomeDirectory : path.StartsWith("~/", StringComparison.Ordinal) ? Combine([context.HomeDirectory, path[2..]]) : path;
}
