namespace Markwardt.ControlScript;

/// <summary>
/// What an instance is doing as opposed to what its file says: states with their values, timers, services and trays with their status, and warnings such as saved data that could not be restored.
/// </summary>
internal sealed record InstanceInspection
{
    /// <summary>
    /// Gets every top-level state with its current value.
    /// </summary>
    public required IReadOnlyList<InstanceStateInfo> States { get; init; }

    /// <summary>
    /// Gets the timers, services and trays.
    /// </summary>
    public required IReadOnlyList<InstanceEntityInfo> Entities { get; init; }

    /// <summary>
    /// Gets the warnings the instance logged about saved data.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>
    /// Gets the names of the open windows.
    /// </summary>
    public IReadOnlyList<string> Windows { get; init; } = [];
}
