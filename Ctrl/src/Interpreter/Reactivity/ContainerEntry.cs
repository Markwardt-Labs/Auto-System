namespace Markwardt.ControlScript;

/// <summary>
/// What the container tracker knows about one container.
/// </summary>
internal sealed class ContainerEntry
{
    /// <summary>
    /// Gets the owning states with the number of paths through which each reaches the container.
    /// </summary>
    public Dictionary<StateCell, int> Owners { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    /// Gets or sets the nested containers counted for this container at the last sync.
    /// </summary>
    public required HashSet<MutableValue> Children { get; set; }
}
