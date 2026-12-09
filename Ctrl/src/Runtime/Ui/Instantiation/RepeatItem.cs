namespace Markwardt.ControlScript;

/// <summary>
/// One live item of repeated content: its key, the reactive cells of its item and index variables, its scope and the lifetime of what was built for it.
/// </summary>
internal sealed class RepeatItem
{
    /// <summary>
    /// Gets the key text that identifies the item among its siblings.
    /// </summary>
    public required string Key { get; init; }

    /// <summary>
    /// Gets the key as a script value, which indexes a node set.
    /// </summary>
    public required ScriptValue KeyValue { get; init; }

    /// <summary>
    /// Gets the cell of the item variable.
    /// </summary>
    public required IStateCell ItemCell { get; init; }

    /// <summary>
    /// Gets the cell of the index variable.
    /// </summary>
    public required IStateCell IndexCell { get; init; }

    /// <summary>
    /// Gets the cell of the position the item is shown at, which equals the index except in a sorted table.
    /// </summary>
    public required IStateCell PositionCell { get; init; }

    /// <summary>
    /// Gets the scope the item's content is evaluated in, holding the item and index variables.
    /// </summary>
    public required IScriptScope Scope { get; init; }

    /// <summary>
    /// Gets what owns the item's bindings and nodes.
    /// </summary>
    public required BuildLifetime Lifetime { get; init; }

    /// <summary>
    /// Gets or sets the content built for the item.
    /// </summary>
    public ChildSegment Content { get; set; } = new StaticSegment([]);
}
