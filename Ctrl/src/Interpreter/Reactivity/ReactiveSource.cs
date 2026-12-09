namespace Markwardt.ControlScript;

/// <summary>
/// A node of the reactive graph that others depend on: a state cell or a derived cell. Its <see cref="Version"/> changes exactly when its value changes, which lets
/// observers skip work when a dependency was invalidated but recomputed to the same value.
/// </summary>
internal interface IReactiveSource
{
    /// <summary>
    /// Gets the name used in cycle errors.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the version of the current value; it increases whenever the value changes.
    /// </summary>
    long Version { get; }

    /// <summary>
    /// Brings the value up to date, recomputing a derived value whose dependencies changed.
    /// </summary>
    void Refresh();

    /// <summary>
    /// Subscribes an observer that is told when the value may have changed.
    /// </summary>
    /// <param name="observer">The observer.</param>
    void AddObserver(IReactiveObserver observer);

    /// <summary>
    /// Removes a subscription.
    /// </summary>
    /// <param name="observer">The observer.</param>
    void RemoveObserver(IReactiveObserver observer);
}
