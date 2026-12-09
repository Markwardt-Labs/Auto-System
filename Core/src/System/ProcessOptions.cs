namespace Markwardt.AutoSystem;

/// <summary>Options for running a process.</summary>
public sealed record ProcessOptions
{
    /// <summary>Gets the working directory.</summary>
    public string? WorkingDirectory { get; init; }

    /// <summary>Gets environment variables to set; a null value removes the variable.</summary>
    public IReadOnlyDictionary<string, string?>? Environment { get; init; }

    /// <summary>Gets a function called with every line the process writes to either output.</summary>
    public Action<string>? OnLine { get; init; }

    /// <summary>Gets text written to standard input.</summary>
    public string? Input { get; init; }
}
