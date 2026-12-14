namespace Markwardt.ControlScript;

/// <summary>
/// The bookkeeping of one load: modules by path, the dependency order and the chain of imports being followed, for cycle detection.
/// </summary>
internal sealed class LoadState
{
    /// <summary>
    /// Gets the modules read so far by resolved path.
    /// </summary>
    public Dictionary<string, LoadedModule> Loaded { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets the modules in dependency order, each after everything it imports.
    /// </summary>
    public List<LoadedModule> Order { get; } = [];

    /// <summary>
    /// Gets the paths of the modules currently being loaded, outermost first.
    /// </summary>
    public List<string> Stack { get; } = [];

    /// <summary>
    /// Gets every file the load read or looked for and did not find.
    /// </summary>
    public HashSet<string> Considered { get; } = new(StringComparer.Ordinal);
}
