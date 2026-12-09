namespace Markwardt.ControlScript;

/// <summary>
/// A folder whose scripts run without approval, never beyond its permission ceiling.
/// </summary>
internal sealed record TrustedDirectory
{
    /// <summary>
    /// Gets the absolute path of the folder.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the permissions scripts in the folder may hold at most.
    /// </summary>
    public required IReadOnlyList<string> MaximumPermissions { get; init; }

    /// <summary>
    /// Gets whether the folder holds the scripts of the system itself, whose windows then carry no runtime header strip. Only a folder listed in the configuration file can be a system folder.
    /// </summary>
    public bool IsSystem { get; init; }
}
