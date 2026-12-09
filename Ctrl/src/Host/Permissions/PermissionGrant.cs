namespace Markwardt.ControlScript;

/// <summary>
/// What an instance is allowed to do: the permissions its entry file declares, narrowed by the ceiling of its trusted folder and by the runtime's denials.
/// </summary>
internal sealed record PermissionGrant
{
    /// <summary>
    /// Gets the permissions the <c>application</c> entity declares, or <see langword="null" /> when it declares none, which allows everything the ceiling allows.
    /// </summary>
    public IReadOnlySet<string>? Permissions { get; init; }

    /// <summary>
    /// Gets the maximum permissions of the trusted folder the script lives in, or <see langword="null" /> for no ceiling.
    /// </summary>
    public IReadOnlySet<string>? Ceiling { get; init; }

    /// <summary>
    /// Gets the permissions denied whatever is declared (a headless runtime, the real machine under tests).
    /// </summary>
    public IReadOnlySet<string> Denied { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets the folders <c>ReadFiles</c> and <c>WriteFiles</c> are limited to, or <see langword="null" /> for the user's files outside the protected locations.
    /// </summary>
    public IReadOnlyList<string>? Paths { get; init; }

    /// <summary>
    /// Gets the data store key prefixes <c>ReadStore</c> and <c>WriteStore</c> are limited to, or <see langword="null" /> for no limit.
    /// </summary>
    public IReadOnlyList<string>? StorePaths { get; init; }

    /// <summary>
    /// Gets the <c>application</c> name that owns the private <c>app/&lt;name&gt;/</c> area of the data store.
    /// </summary>
    public string ApplicationName { get; init; } = string.Empty;
}
