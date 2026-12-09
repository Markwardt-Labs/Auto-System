namespace Markwardt.ControlScript;

/// <summary>
/// Options of an analysis run.
/// </summary>
internal sealed record AnalysisOptions
{
    /// <summary>
    /// Gets the shared library folder that <c>lib:</c> imports resolve in, or null when none is configured.
    /// </summary>
    public string? LibraryDirectory { get; init; }

    /// <summary>
    /// Gets a value indicating whether warnings are produced besides errors.
    /// </summary>
    public bool IncludeWarnings { get; init; } = true;

    /// <summary>
    /// Gets texts that stand in for files on disk, by absolute path, so that edits can be checked before they are written.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Overlays { get; init; }
}
