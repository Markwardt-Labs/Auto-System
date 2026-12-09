namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of analyzing a program.
/// </summary>
internal sealed record AnalysisResult
{
    /// <summary>
    /// Gets every diagnostic of every module, sorted by file and position.
    /// </summary>
    public required IReadOnlyList<Diagnostic> Diagnostics { get; init; }

    /// <summary>
    /// Gets the analyzed modules, the entry module first and imported modules after it.
    /// </summary>
    public required IReadOnlyList<ModuleInfo> Modules { get; init; }

    /// <summary>
    /// Gets the permissions that the program needs.
    /// </summary>
    public required PermissionReport Permissions { get; init; }

    /// <summary>
    /// Gets the entry module.
    /// </summary>
    public ModuleInfo Entry => Modules[0];

    /// <summary>
    /// Gets a value indicating whether any diagnostic is an error.
    /// </summary>
    public bool HasErrors => Diagnostics.Any(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

    /// <summary>
    /// Finds a module by path.
    /// </summary>
    /// <param name="path">The module path.</param>
    /// <returns>The module, or null.</returns>
    public ModuleInfo? Find(string path)
        => Modules.FirstOrDefault(module => module.Path == path);
}
