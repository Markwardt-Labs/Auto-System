namespace Markwardt.AutoSystem;

/// <summary>Which browser is installed and how.</summary>
public sealed record BrowserInstallOptions
{
    /// <summary>Gets the Debian package that provides the browser.</summary>
    public string Package { get; init; } = "firefox-esr";

    /// <summary>Gets the path of the program the package installs, which tells whether it is there.</summary>
    public string CommandPath { get; init; } = "/usr/bin/firefox-esr";

    /// <summary>Gets the prefix that gains the rights to install packages, such as sudo -n, or empty when none is needed.</summary>
    public IReadOnlyList<string> Elevate { get; init; } = ["sudo", "-n"];
}
