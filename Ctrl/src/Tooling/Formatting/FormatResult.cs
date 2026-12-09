namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of formatting a source text.
/// </summary>
internal sealed record FormatResult
{
    /// <summary>
    /// Gets the formatted text, or the original text when formatting did not succeed.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text differs from the original.
    /// </summary>
    public required bool Changed { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text could be formatted.
    /// </summary>
    public required bool Succeeded { get; init; }

    /// <summary>
    /// Gets the syntax errors that prevented formatting.
    /// </summary>
    public required IReadOnlyList<Diagnostic> Diagnostics { get; init; }
}
