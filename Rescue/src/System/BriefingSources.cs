namespace Markwardt.AutoSystem.Rescue;

/// <summary>The places on the computer that the briefing reads.</summary>
internal sealed record BriefingSources
{
    /// <summary>Gets the folder where the compositor leaves its markers.</summary>
    public string Runtime { get; init; } = "/run/auto-system";

    /// <summary>Gets the log of the package manager.</summary>
    public string PackageLog { get; init; } = "/var/log/dpkg.log";

    /// <summary>Gets the file that names the operating system.</summary>
    public string Release { get; init; } = "/etc/os-release";

    /// <summary>Gets the folder that lists the graphics devices.</summary>
    public string Graphics { get; init; } = "/sys/class/drm";

    /// <summary>Gets the file that names the running kernel.</summary>
    public string Kernel { get; init; } = "/proc/sys/kernel/osrelease";
}
