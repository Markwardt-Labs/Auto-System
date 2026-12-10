namespace Markwardt.AutoSystem.Rescue;

/// <summary>Where the rescue app finds the scripts it protects and keeps its own files. The defaults are those of the image.</summary>
internal sealed record RescuePaths
{
    /// <summary>Builds the locations from the environment.</summary>
    /// <param name="read">Reads an environment variable.</param>
    public static RescuePaths From(Func<string, string?> read)
    {
        string data = read("AUTOSYS_DATA") ?? "/var/lib/auto-system";
        return new RescuePaths
        {
            Data = data,
            Scripts = read("AUTOSYS_SCRIPTS") ?? "/usr/share/auto-system/System",
            Factory = read("AUTOSYS_FACTORY") ?? "/usr/share/auto-system/factory",
        };
    }

    /// <summary>Gets the folder for state that survives restarts, shared with the shell.</summary>
    public required string Data { get; init; }

    /// <summary>Gets the folder with the scripts of the shell, which the user and the agent may change.</summary>
    public required string Scripts { get; init; }

    /// <summary>Gets the read-only copy of the scripts the system shipped with.</summary>
    public required string Factory { get; init; }

    /// <summary>Gets the folder with the earlier versions of the scripts.</summary>
    public string History => Path.Combine(Data, "script-history");

    /// <summary>Gets the file with the notes the agent keeps about a repair.</summary>
    public string Notes => Path.Combine(Data, "rescue", "notes.md");

    /// <summary>Gets the folder that holds the rescue conversations while they run.</summary>
    public string Sessions => Path.Combine(Data, "rescue", "sessions");
}
