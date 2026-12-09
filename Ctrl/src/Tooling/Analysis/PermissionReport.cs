namespace Markwardt.ControlScript;

/// <summary>
/// The permissions a program needs according to its reachable calls, next to what its application entity declares.
/// </summary>
internal sealed record PermissionReport
{
    /// <summary>
    /// Gets every need found in the reachable code, one per call.
    /// </summary>
    public required IReadOnlyList<PermissionNeed> Needs { get; init; }

    /// <summary>
    /// Gets the declared permissions of the entry module, or null when it declares none and so asks for everything.
    /// </summary>
    public IReadOnlyList<string>? Declared { get; init; }

    /// <summary>
    /// Gets the distinct permissions that are needed.
    /// </summary>
    public IReadOnlyList<string> Required => [.. Needs.Select(need => need.Permission).Distinct().Order(StringComparer.Ordinal)];

    /// <summary>
    /// Gets the needed permissions that are not declared. Empty when nothing is declared.
    /// </summary>
    public IReadOnlyList<string> Missing => Declared is null ? [] : [.. Required.Where(permission => !Declared.Contains(permission))];
}
