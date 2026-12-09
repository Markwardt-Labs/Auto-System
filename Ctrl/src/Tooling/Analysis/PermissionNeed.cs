namespace Markwardt.ControlScript;

/// <summary>
/// A permission that a call of a script needs.
/// </summary>
internal sealed record PermissionNeed
{
    /// <summary>
    /// Gets the permission name, a member of the <c>Permission</c> enumeration.
    /// </summary>
    public required string Permission { get; init; }

    /// <summary>
    /// Gets what needs it, such as <c>Process.Run</c> or <c>shared state</c>.
    /// </summary>
    public required string Source { get; init; }

    /// <summary>
    /// Gets where the call is.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
