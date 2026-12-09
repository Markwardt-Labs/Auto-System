namespace Markwardt.ControlScript;

/// <summary>
/// Collects every declaration and use of a symbol across a file and all the files that import it, resolving names by scope rather than by spelling.
/// </summary>
internal interface IReferenceIndex
{
    /// <summary>
    /// Collects the references to a symbol.
    /// </summary>
    /// <param name="path">The absolute path of the file that declares the symbol.</param>
    /// <param name="name">A top-level name or a qualified name such as <c>TodoItem.Done</c>.</param>
    /// <param name="overlays">Texts that stand in for files on disk, or null.</param>
    /// <param name="cancellation">Cancels the search.</param>
    /// <returns>The references.</returns>
    ValueTask<ReferenceSet> Collect(string path, string name, IReadOnlyDictionary<string, string>? overlays = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class ReferenceIndex(IAnalyzer analyzer, ISymbolLocator locator, IScriptCatalog catalog, IModuleSource source) : IReferenceIndex
{
    /// <inheritdoc />
    public async ValueTask<ReferenceSet> Collect(string path, string name, IReadOnlyDictionary<string, string>? overlays = null, CancellationToken cancellation = default)
    {
        string full = Path.GetFullPath(path);
        AnalysisOptions options = new() { Overlays = overlays };
        AnalysisResult entry = await analyzer.Analyze(full, options, cancellation);
        Dictionary<string, ModuleInfo> modules = new(StringComparer.Ordinal);
        foreach (ModuleInfo module in entry.Modules)
        {
            modules[module.Path] = module;
        }

        Symbol? symbol = locator.Locate(entry.Entry, name);
        if (symbol is null)
        {
            return new() { Found = false, Name = name, Entry = entry, Candidates = locator.Suggest(entry.Entry, name), Modules = modules };
        }

        if (symbol.Module != full)
        {
            return await Collect(symbol.Module, symbol.QualifiedName, overlays, cancellation);
        }

        List<SymbolReference> references = [.. entry.Modules.SelectMany(module => module.References).Where(reference => ReferenceEquals(reference.Symbol, symbol))];
        List<UncertainUse> uncertain = [.. entry.Modules.SelectMany(module => module.UncertainMembers).Where(use => use.Name == symbol.Name)];
        List<string> skipped = [];
        string stem = Path.GetFileNameWithoutExtension(full);
        string[] needles = stem == "Index" ? [stem, Path.GetFileName(Path.GetDirectoryName(full)) ?? stem] : [stem];
        foreach (string candidate in await catalog.List(catalog.Root(full), cancellation))
        {
            if (candidate == full)
            {
                continue;
            }

            string? text = overlays is not null && overlays.TryGetValue(candidate, out string? overlay) ? overlay : await Read(candidate, cancellation);
            if (text is null || !needles.Any(needle => text.Contains(needle, StringComparison.Ordinal)))
            {
                continue;
            }

            AnalysisResult result = await analyzer.Analyze(candidate, options, cancellation);
            if (result.Entry.Parsed.HasErrors)
            {
                skipped.Add(candidate);
                continue;
            }

            ModuleInfo? target = result.Find(full);
            Symbol? found = target is null ? null : locator.Locate(target, name);
            if (found is null)
            {
                continue;
            }

            foreach (ModuleInfo module in result.Modules)
            {
                modules.TryAdd(module.Path, module);
                references.AddRange(module.References.Where(reference => ReferenceEquals(reference.Symbol, found)));
                uncertain.AddRange(module.UncertainMembers.Where(use => use.Name == found.Name));
            }
        }

        return new()
        {
            Found = true,
            Name = name,
            Entry = entry,
            Symbol = symbol,
            References = [.. references
                .DistinctBy(reference => (reference.Span.File, reference.Span.Start.Offset))
                .OrderBy(reference => reference.Span.File, StringComparer.Ordinal)
                .ThenBy(reference => reference.Span.Start.Offset)],
            Uncertain = [.. uncertain.DistinctBy(use => (use.Span.File, use.Span.Start.Offset)).OrderBy(use => use.Span.File, StringComparer.Ordinal).ThenBy(use => use.Span.Start.Offset)],
            Modules = modules,
            Skipped = skipped,
        };
    }

    private async ValueTask<string?> Read(string path, CancellationToken cancellation = default)
    {
        ReadOnlyMemory<byte>? bytes = await source.Read(path, cancellation);
        return bytes is null ? null : Encoding.UTF8.GetString(bytes.Value.Span);
    }
}
