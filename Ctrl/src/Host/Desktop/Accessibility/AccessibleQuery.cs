namespace Markwardt.ControlScript;

/// <summary>
/// What to look for in the accessibility tree.
/// </summary>
internal sealed record AccessibleQuery
{
    /// <summary>
    /// Gets the application name to match (case-insensitive substring), or <see langword="null" /> for every application.
    /// </summary>
    public string? Application { get; init; }

    /// <summary>
    /// Gets the <c>AccessibleRole</c> member name to match, or <see langword="null" />.
    /// </summary>
    public string? Role { get; init; }

    /// <summary>
    /// Gets the name substring to match (case-insensitive), or <see langword="null" />.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the element whose subtree is searched, or <see langword="null" /> to search the applications.
    /// </summary>
    public AccessibleRef? Root { get; init; }

    /// <summary>
    /// Gets whether to collect every match instead of stopping at the first.
    /// </summary>
    public bool All { get; init; }
}
