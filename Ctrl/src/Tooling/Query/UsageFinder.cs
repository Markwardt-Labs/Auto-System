namespace Markwardt.ControlScript;

/// <summary>
/// Lists every place a name is declared and used, scope aware, across a file and the files that import it.
/// </summary>
internal interface IUsageFinder
{
    /// <summary>
    /// Finds the usages of a name.
    /// </summary>
    /// <param name="path">The absolute path of the file that declares the name.</param>
    /// <param name="name">A top-level name or a qualified name such as <c>TodoItem.Done</c>, <c>Page.Overview</c>, <c>MainWindow.AddButton</c> or <c>Add.name</c>.</param>
    /// <param name="cancellation">Cancels the search.</param>
    /// <returns>The usages with kind and line.</returns>
    ValueTask<UsageResult> Find(string path, string name, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class UsageFinder(IReferenceIndex index) : IUsageFinder
{
    /// <inheritdoc />
    public async ValueTask<UsageResult> Find(string path, string name, CancellationToken cancellation = default)
    {
        ReferenceSet set = await index.Collect(path, name, null, cancellation);
        if (!set.Found || set.Symbol is null)
        {
            return new() { Found = false, Name = name, Candidates = set.Candidates };
        }

        return new()
        {
            Found = true,
            Name = name,
            Kind = set.Symbol.Kind.ToString(),
            Usages = [.. set.References.Select(reference => Describe(set, reference.Span, reference.Kind))],
            Uncertain = [.. set.Uncertain.Select(use => Describe(set, use.Span, ReferenceKind.Read))],
            Skipped = set.Skipped,
        };
    }

    private UsageInfo Describe(ReferenceSet set, SourceSpan span, ReferenceKind kind)
        => new()
        {
            File = span.File,
            Line = span.Line,
            Column = span.Column,
            Kind = kind,
            Span = span,
            Text = set.Modules.TryGetValue(span.File, out ModuleInfo? module) ? module.Parsed.Source.GetLineText(span.Line).Trim() : string.Empty,
        };
}
