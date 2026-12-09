namespace Markwardt.ControlScript;

/// <summary>
/// A suggested repair of a diagnostic, made of text edits.
/// </summary>
internal sealed record DiagnosticFix
{
    /// <summary>
    /// The description shown to the user.
    /// </summary>
    public required string Description { get; init; }

    /// <summary>
    /// The edits that apply the fix.
    /// </summary>
    public required IReadOnlyList<TextEdit> Edits { get; init; }
}
