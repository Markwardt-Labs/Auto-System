namespace Markwardt.ControlScript;

/// <summary>
/// Analyzes a file and its imports and packages the diagnostics for rendering.
/// </summary>
internal interface IScriptChecker
{
    /// <summary>
    /// Checks a file.
    /// </summary>
    /// <param name="path">The file path.</param>
    /// <param name="relativeTo">A folder that paths are shown relative to in compact and human output, or null.</param>
    /// <param name="cancellation">A token cancelling the check.</param>
    /// <returns>The report.</returns>
    ValueTask<DiagnosticReport> Check(string path, string? relativeTo = null, CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class ScriptChecker(IToolingServices tooling, IRuntimeLocations locations) : IScriptChecker
{
    /// <inheritdoc />
    public async ValueTask<DiagnosticReport> Check(string path, string? relativeTo = null, CancellationToken cancellation = default)
    {
        string full = Path.GetFullPath(path);
        AnalysisResult result = await tooling.Analyzer.Analyze(full, new AnalysisOptions { LibraryDirectory = Path.Combine(Path.GetDirectoryName(locations.ConfigurationFile)!, "lib") }, cancellation);
        Dictionary<string, string> sources = new(StringComparer.Ordinal);
        foreach (ModuleInfo module in result.Modules)
        {
            sources[module.Path] = module.Parsed.Source.Text;
        }

        return new() { File = full, Diagnostics = result.Diagnostics, Sources = sources, RelativeTo = relativeTo };
    }
}
