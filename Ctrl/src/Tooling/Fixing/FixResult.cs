namespace Markwardt.ControlScript;

/// <summary>
/// The outcome of applying the suggested fixes of a file.
/// </summary>
internal sealed record FixResult
{
    /// <summary>
    /// Gets the text after the fixes.
    /// </summary>
    public required string Text { get; init; }

    /// <summary>
    /// Gets the fixes that were applied, in order.
    /// </summary>
    public required IReadOnlyList<AppliedFix> Applied { get; init; }

    /// <summary>
    /// Gets the diagnostics that remain after the fixes.
    /// </summary>
    public required IReadOnlyList<Diagnostic> Remaining { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text differs from the input.
    /// </summary>
    public bool Changed { get; init; }
}
