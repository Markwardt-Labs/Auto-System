namespace Markwardt.ControlScript;

/// <summary>
/// Applies the unambiguous suggested fixes of the diagnostics of a file until none remain.
/// </summary>
internal interface IFixer
{
    /// <summary>
    /// Fixes a file.
    /// </summary>
    /// <param name="path">The absolute path of the file.</param>
    /// <param name="text">The current text of the file.</param>
    /// <param name="cancellation">Cancels the fixing.</param>
    /// <returns>The fixed text, the fixes applied and the diagnostics that remain.</returns>
    ValueTask<FixResult> Fix(string path, string text, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class Fixer(IAnalyzer analyzer, ITextEdits edits) : IFixer
{
    private readonly int maximumRounds = 10;

    /// <inheritdoc />
    public async ValueTask<FixResult> Fix(string path, string text, CancellationToken cancellation = default)
    {
        string current = text;
        List<AppliedFix> applied = [];
        AnalysisResult result = await analyzer.Analyze(path, current, null, cancellation);
        for (int round = 0; round < maximumRounds; round++)
        {
            List<(Diagnostic Diagnostic, DiagnosticFix Fix)> candidates = [.. result.Diagnostics
                .Where(diagnostic => diagnostic.Span.File == path && diagnostic.Fixes.Count == 1 && diagnostic.Fixes[0].Edits.Count > 0)
                .Select(diagnostic => (diagnostic, diagnostic.Fixes[0]))
                .OrderBy(pair => pair.Item1.Span.Start.Offset)];
            List<(Diagnostic Diagnostic, DiagnosticFix Fix)> chosen = [];
            List<TextEdit> chosenEdits = [];
            foreach ((Diagnostic diagnostic, DiagnosticFix fix) in candidates)
            {
                List<TextEdit> trial = [.. chosenEdits, .. fix.Edits];
                if (edits.Validate(current.Length, trial) is not null)
                {
                    continue;
                }

                chosen.Add((diagnostic, fix));
                chosenEdits = trial;
            }

            if (chosen.Count == 0)
            {
                break;
            }

            string next = edits.Apply(current, edits.Distinct(chosenEdits));
            AnalysisResult after = await analyzer.Analyze(path, next, null, cancellation);
            if (next == current || CountSyntaxErrors(after) > CountSyntaxErrors(result))
            {
                break;
            }

            applied.AddRange(chosen.Select(pair => new AppliedFix { Code = pair.Diagnostic.Code, Description = pair.Fix.Description, Span = pair.Diagnostic.Span }));
            current = next;
            result = after;
        }

        return new() { Text = current, Applied = applied, Remaining = result.Diagnostics, Changed = current != text };
    }

    private int CountSyntaxErrors(AnalysisResult result)
        => result.Diagnostics.Count(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error && diagnostic.Code.StartsWith("E01", StringComparison.Ordinal));
}
