namespace Markwardt.ControlScript;

internal sealed partial class ModuleChecker
{
    /// <summary>
    /// Records a casing issue when a declared name does not follow the casing of what it declares.
    /// </summary>
    /// <param name="symbol">The declared symbol.</param>
    /// <param name="camel">True when the name must be camelCase, false for PascalCase.</param>
    /// <param name="what">What the symbol declares, for the message.</param>
    private void CheckCasing(Symbol symbol, bool camel, string what)
        => CheckCasingOf(symbol.Name, symbol.NameSpan, !camel, what);

    /// <summary>
    /// Records a casing issue for a declared name.
    /// </summary>
    /// <param name="name">The declared name.</param>
    /// <param name="span">The span of the name.</param>
    /// <param name="pascal">True when the name must be PascalCase, false for camelCase.</param>
    /// <param name="what">What the name declares, for the message.</param>
    private void CheckCasingOf(string name, SourceSpan span, bool pascal, string what)
    {
        if (name.Length == 0 || name[0] == '_' || !char.IsLetter(name[0]))
        {
            return;
        }

        if (pascal ? char.IsUpper(name[0]) : char.IsLower(name[0]))
        {
            return;
        }

        module.CasingIssues.Add(new() { Name = name, Span = span, IsCamel = !pascal, What = what });
    }

    /// <summary>
    /// Turns the recorded casing issues into warnings whose fix renames the declaration and every use in this module.
    /// </summary>
    private void ReportCasing()
    {
        foreach (CasingIssue issue in module.CasingIssues)
        {
            string corrected = (issue.IsCamel ? char.ToLowerInvariant(issue.Name[0]) : char.ToUpperInvariant(issue.Name[0])) + issue.Name[1..];
            Symbol? symbol = module.Symbols.FirstOrDefault(candidate => candidate.Kind != SymbolKind.Import && candidate.Name == issue.Name && candidate.NameSpan.Start.Offset == issue.Span.Start.Offset && candidate.Module == module.Path);
            List<TextEdit> edits = [];
            if (symbol is not null && !module.Symbols.Any(candidate => candidate.Name == corrected && candidate.Kind == symbol.Kind && candidate.Module == module.Path && ReferenceEquals(candidate.Parent, symbol.Parent)))
            {
                foreach (SymbolReference reference in module.References.Where(reference => ReferenceEquals(reference.Symbol, symbol)).DistinctBy(reference => reference.Span.Start.Offset))
                {
                    edits.Add(new() { Span = reference.Span, NewText = corrected });
                }
            }

            Warning(
                codes.Casing,
                $"'{issue.Name}' names {issue.What}, so it is written {(issue.IsCamel ? "camelCase" : "PascalCase")}",
                issue.Span,
                $"write '{corrected}'",
                edits.Count == 0 ? [] : [new() { Description = $"rename to '{corrected}'", Edits = edits }]);
        }
    }
}
