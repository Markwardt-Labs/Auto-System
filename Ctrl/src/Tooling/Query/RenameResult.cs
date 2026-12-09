namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of a rename: the new text of every file it changes, or why it was refused.
/// </summary>
internal sealed record RenameResult
{
    /// <summary>
    /// Gets a value indicating whether the rename was prepared. Nothing is written by the renamer itself.
    /// </summary>
    public required bool Success { get; init; }

    /// <summary>
    /// Gets why the rename was refused, or null.
    /// </summary>
    public string? Problem { get; init; }

    /// <summary>
    /// Gets the names closest to the old name when it was not found.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; init; } = [];

    /// <summary>
    /// Gets the new text of each changed file, by absolute path.
    /// </summary>
    public IReadOnlyDictionary<string, string> Files { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets the original text of each changed file, by absolute path.
    /// </summary>
    public IReadOnlyDictionary<string, string> Originals { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets the edits applied to each changed file, by absolute path, against its original text.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<TextEdit>> Edits { get; init; } = new Dictionary<string, IReadOnlyList<TextEdit>>();

    /// <summary>
    /// Gets a value indicating whether nothing was written, so the rendering shows what would change instead of what changed.
    /// </summary>
    public bool DryRun { get; init; }

    /// <summary>
    /// Gets the number of places that were changed.
    /// </summary>
    public int Occurrences { get; init; }

    /// <summary>
    /// Gets errors that the rename would introduce, when it was refused for that reason.
    /// </summary>
    public IReadOnlyList<Diagnostic> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets places where a member or argument of the old name is used on a value of unknown type, which this rename did not change.
    /// </summary>
    public IReadOnlyList<UsageInfo> Uncertain { get; init; } = [];

    /// <summary>
    /// Gets importer files with syntax errors that could not be searched.
    /// </summary>
    public IReadOnlyList<string> Skipped { get; init; } = [];
}
