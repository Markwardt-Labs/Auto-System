namespace Markwardt.ControlScript;

/// <summary>
/// Prints one entity, function, test or named node subtree with its doc comment, which replaces reading the whole file.
/// </summary>
internal interface IShower
{
    /// <summary>
    /// Shows a target.
    /// </summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="name">A top-level name or a node path such as <c>MainWindow.AddButton</c>.</param>
    /// <param name="withUsages">Whether to list the lines that use the target.</param>
    /// <param name="cancellation">Cancels the work.</param>
    /// <returns>The source of the target and, when asked, its usages.</returns>
    ValueTask<ShowResult> Show(string path, string name, bool withUsages = false, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Shower(IAnalyzer analyzer, ITargetFinder targets, ISymbolLocator locator, IUsageFinder usages) : IShower
{
    /// <inheritdoc />
    public async ValueTask<ShowResult> Show(string path, string name, bool withUsages = false, CancellationToken cancellation = default)
    {
        AnalysisResult result = await analyzer.Analyze(path, null, cancellation);
        ModuleInfo module = result.Entry;
        if (module.Parsed.HasErrors)
        {
            return new() { Found = false, Name = name, File = path };
        }

        TargetInfo? target = targets.Find(module, name);
        if (target is null && locator.Locate(module, name) is { } symbol && symbol.Module != module.Path && result.Find(symbol.Module) is { } declaring)
        {
            target = targets.Find(declaring, symbol.QualifiedName);
        }

        if (target is null)
        {
            return new() { Found = false, Name = name, File = path, Candidates = targets.Suggest(module, name) };
        }

        string text = target.Module.Parsed.Source.Text;
        string body = text[target.Start..target.End];
        string[] lines = body.Split('\n');
        int dedent = target.Symbol is { Kind: SymbolKind.Node } ? target.Indent : 0;
        if (dedent > 0)
        {
            lines = [.. lines.Select(line => line.StartsWith(new string(' ', dedent), StringComparison.Ordinal) ? line[dedent..] : line.TrimStart(' '))];
        }

        IReadOnlyList<UsageInfo> uses = [];
        if (withUsages)
        {
            UsageResult found = await usages.Find(path, name, cancellation);
            uses = [.. found.Usages.Where(usage => usage.Kind != ReferenceKind.Declaration)];
        }

        return new()
        {
            Found = true,
            Name = name,
            File = ReferenceEquals(target.Module, module) ? path : target.Module.Path,
            Kind = target.Kind,
            StartLine = target.StartLine,
            EndLine = target.EndLine,
            Text = string.Join('\n', lines).TrimEnd(),
            Usages = uses,
        };
    }
}
