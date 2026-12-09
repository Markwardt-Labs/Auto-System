namespace Markwardt.ControlScript;

/// <summary>
/// A fix that was applied to a file.
/// </summary>
internal sealed record AppliedFix
{
    /// <summary>
    /// Gets the code of the diagnostic that was fixed.
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// Gets what the fix did.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// Gets where the diagnostic was before the fix.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
