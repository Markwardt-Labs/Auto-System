namespace Markwardt.AutoSystem.Tests;

/// <summary>Finds the repository and the Debian build root the compositor tests run in.</summary>
public static class ChrootRoot
{
    /// <summary>Gets the repository root.</summary>
    public static string Repository { get; } = FindRepository();

    /// <summary>Gets the path of the chroot runner script.</summary>
    public static string Runner => Path.Combine(Repository, "Scripts", "Support", "chroot-run.sh");

    /// <summary>Gets the reason the compositor tests cannot run here, or null when they can.</summary>
    public static string? SkipReason { get; } = DetermineSkipReason();

    /// <summary>Gets the user and group the tests run the compositor as, so the test process can talk to it.</summary>
    public static string UserSpec => $"{Id("-u")}:{Id("-g")}";

    private static int Id(string option)
        => int.Parse(System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("id", option) { RedirectStandardOutput = true })!.StandardOutput.ReadToEnd().Trim(), System.Globalization.CultureInfo.InvariantCulture);

    private static string FindRepository()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "AutoSystem.slnx")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("The repository root was not found.");
    }

    private static string? DetermineSkipReason()
    {
        if (!Directory.Exists(Path.Combine(Repository, ".build", "trixie")))
        {
            return "The Debian build root .build/trixie does not exist.";
        }

        if (!File.Exists(Path.Combine(Repository, ".build", "cbuild", "auto-system-compositor")))
        {
            return "The compositor is not built (.build/cbuild).";
        }

        using System.Diagnostics.Process sudo = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("sudo", "-n true") { RedirectStandardError = true })!;
        sudo.WaitForExit();
        return sudo.ExitCode == 0 ? null : "Passwordless sudo is not available.";
    }
}
