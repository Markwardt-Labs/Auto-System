namespace Markwardt.ControlScript;

/// <summary>
/// How many root nodes a component has, as far as its source says.
/// </summary>
internal enum ComponentRootShape
{
    /// <summary>
    /// Exactly one widget, always.
    /// </summary>
    Fixed,

    /// <summary>
    /// Never a single root.
    /// </summary>
    Never,

    /// <summary>
    /// Decided while it runs, by control flow or slot content at the root.
    /// </summary>
    Varying,
}
