namespace Markwardt.ControlScript;

/// <summary>
/// Work that runs when a batch ends: an effect run or a binding update.
/// </summary>
internal interface IScheduledWork
{
    /// <summary>
    /// Gets the name used in diagnostics.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Gets the creation order, which makes the order of a flush deterministic.
    /// </summary>
    long Order { get; }

    /// <summary>
    /// Gets whether the work is a binding update, which runs before effects.
    /// </summary>
    bool IsBinding { get; }

    /// <summary>
    /// Gets the names of the sources the work currently depends on, for cycle diagnostics.
    /// </summary>
    IEnumerable<string> DependencyNames { get; }

    /// <summary>
    /// Runs the work.
    /// </summary>
    void Run();
}
