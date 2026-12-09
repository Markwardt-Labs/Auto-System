namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of a structural edit: the new text, or why the edit was refused and the file left alone.
/// </summary>
internal sealed record EditResult
{
    /// <summary>
    /// Gets a value indicating whether the edit may be written: it parsed and introduced no errors, or it was forced.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// Gets the resulting text, checked and formatted. When the edit was refused this is the original text.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets why the edit was refused, or null.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// Gets the errors the edit introduced.
    /// </summary>
    public IReadOnlyList<Diagnostic> Introduced { get; init; } = [];

    /// <summary>
    /// Gets the names closest to a target that was not found.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; init; } = [];

    /// <summary>
    /// Gets a unified diff of the change, or an empty string when nothing changed.
    /// </summary>
    public string Diff { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the edit introduced errors and was applied anyway because it was forced.
    /// </summary>
    public bool Forced { get; init; }
}
