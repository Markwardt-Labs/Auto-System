namespace Markwardt.ControlScript;

/// <summary>
/// The status of a timer, service or tray of a running instance.
/// </summary>
internal sealed record InstanceEntityInfo
{
    /// <summary>
    /// Gets the kind: <c>Timer</c>, <c>Service</c> or <c>Tray</c>.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the entity name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets whether the entity is running (a tray: visible).
    /// </summary>
    public required bool IsRunning { get; init; }
}
