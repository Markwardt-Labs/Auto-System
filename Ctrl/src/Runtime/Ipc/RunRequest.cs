namespace Markwardt.ControlScript;

/// <summary>
/// A request to start a file as an instance.
/// </summary>
internal sealed record RunRequest
{
    /// <summary>
    /// Gets the absolute path of the file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the arguments after the file, bound to the parameters of <c>Main</c>.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>
    /// Gets the instance name, or null to use the application or file name.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets a value indicating whether the reply is held until the instance has ended.
    /// </summary>
    public bool Wait { get; init; }

    /// <summary>
    /// Gets the working directory of the instance.
    /// </summary>
    public string? WorkingDirectory { get; init; }
}
