namespace Markwardt.ControlScript;

/// <summary>
/// One row of <c>ctrl ps</c>: what the runtime knows about an instance.
/// </summary>
internal sealed record InstanceInfo
{
    /// <summary>
    /// Gets the instance id.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the instance name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the absolute path of the entry file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets the <c>Description</c> of the file's <c>application</c>, if it has one.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    /// Gets the status name in lowercase, such as <c>running</c> or <c>stopped</c>.
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Gets the start time.
    /// </summary>
    public required DateTimeOffset StartedAt { get; init; }

    /// <summary>
    /// Gets the number of open windows.
    /// </summary>
    public int Windows { get; init; }

    /// <summary>
    /// Gets the exit code once the instance has ended.
    /// </summary>
    public int? ExitCode { get; init; }
}
