namespace Markwardt.AutoSystem;

/// <summary>Finds the command line tools of the agents and holds the shell code their installers share.</summary>
public static class AgentCommands
{
    /// <summary>Gets the home folder of the user the shell runs as.</summary>
    public static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    /// <summary>Gets shell code that defines <c>download URL FILE LOW HIGH TEXT</c>: it downloads a file and prints <c>@progress</c> lines that map the download onto the range LOW to HIGH of the install.</summary>
    public static string DownloadFunction { get; } = """
        download() {
          curl -fL --progress-bar -o "$2" "$1" 2>&1 | tr '\r' '\n' | while read -r line; do
            p=$(printf '%s' "$line" | grep -o '[0-9]\{1,3\}\.[0-9]%\|[0-9]\{1,3\}%' | tail -n 1 | cut -d. -f1 | tr -d '%') || true
            if [ -n "$p" ]; then echo "@progress $(( $3 + ($4 - $3) * p / 100 )) $5"; fi
          done
        }
        """;

    /// <summary>Finds a command in the search path or in extra folders.</summary>
    /// <param name="command">The command name.</param>
    /// <param name="extraDirectories">Folders to look in after the search path.</param>
    /// <returns>The full path, or null when the command is not installed.</returns>
    public static string? Find(string command, params string[] extraDirectories)
        => (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(':', StringSplitOptions.RemoveEmptyEntries)
            .Concat(extraDirectories)
            .Select(directory => Path.Combine(directory, command))
            .FirstOrDefault(File.Exists);
}
