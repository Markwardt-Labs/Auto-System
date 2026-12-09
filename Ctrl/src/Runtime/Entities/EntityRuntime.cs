namespace Markwardt.ControlScript;

/// <summary>
/// The live side of a timer, service or tray entity: answers the members scripts read and reports its status.
/// </summary>
internal interface IEntityRuntime : IEntityMembers, IDisposable
{
    /// <summary>
    /// Gets the kind: <c>Timer</c>, <c>Service</c> or <c>Tray</c>.
    /// </summary>
    string Kind { get; }

    /// <summary>
    /// Gets the entity name.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets whether the entity is running.
    /// </summary>
    bool IsRunning { get; }

    /// <summary>
    /// Starts the entity as the instance does when it starts: unpaused timers, services and visible trays begin.
    /// </summary>
    void Launch();

    /// <summary>
    /// Stops the entity and waits for it to wind down.
    /// </summary>
    /// <param name="cancellation">Stops waiting.</param>
    /// <returns>A task completing when it has stopped.</returns>
    ValueTask Stop(CancellationToken cancellation = default);
}
