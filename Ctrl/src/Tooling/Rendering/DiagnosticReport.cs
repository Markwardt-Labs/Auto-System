namespace Markwardt.ControlScript;

/// <summary>
/// The diagnostics of one checked file with what a renderer needs to show them.
/// </summary>
internal sealed record DiagnosticReport
{
    /// <summary>
    /// Gets the file that was checked.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the diagnostics, sorted by file and position.
    /// </summary>
    public required IReadOnlyList<Diagnostic> Diagnostics { get; init; }

    /// <summary>
    /// Gets the text of the files the diagnostics point into, by path, so the human format can show source lines.
    /// </summary>
    public IReadOnlyDictionary<string, string> Sources { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets a folder that file paths in compact and human output are shown relative to, or null for absolute paths.
    /// </summary>
    public string? RelativeTo { get; init; }

    /// <summary>
    /// Gets a value indicating whether no diagnostic is an error.
    /// </summary>
    public bool Ok => Diagnostics.All(diagnostic => diagnostic.Severity != DiagnosticSeverity.Error);
}
