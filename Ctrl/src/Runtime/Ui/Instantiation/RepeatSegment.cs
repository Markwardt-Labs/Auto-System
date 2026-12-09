namespace Markwardt.ControlScript;

/// <summary>
/// The segment of a <c>for</c> loop or a list row set: items are matched by key across updates, so an item that stays keeps its nodes, its component state and its position in the tree, and only its item and index variables are updated.
/// </summary>
internal sealed class RepeatSegment : SegmentGroup, IDisposable
{
    /// <summary>
    /// Creates an empty repeat segment.
    /// </summary>
    /// <param name="graph">Creates the cells of the item and index variables.</param>
    /// <param name="window">The window.</param>
    /// <param name="lifetime">The lifetime that owns the segment; each item gets a child lifetime.</param>
    /// <param name="scope">The scope the items' scopes derive from.</param>
    /// <param name="itemName">The name of the item variable, or <see langword="null" /> for none.</param>
    /// <param name="indexName">The name of the index variable, or <see langword="null" /> for none.</param>
    /// <param name="keyOf">Computes the key of an entry, or returns <see langword="null" /> to match by position.</param>
    /// <param name="build">Builds the content of a new item.</param>
    public RepeatSegment(IReactiveGraph graph, IWindowInstance window, BuildLifetime lifetime, IScriptScope scope, string? itemName, string? indexName, Func<RepeatEntry, ScriptValue?> keyOf, Func<RepeatItem, ChildSegment> build)
    {
        this.graph = graph;
        this.window = window;
        this.lifetime = lifetime;
        this.scope = scope;
        this.itemName = itemName;
        this.indexName = indexName;
        this.keyOf = keyOf;
        this.build = build;
        lifetime.Add(this);
    }

    private readonly IReactiveGraph graph;
    private readonly IWindowInstance window;
    private readonly BuildLifetime lifetime;
    private readonly IScriptScope scope;
    private readonly string? itemName;
    private readonly string? indexName;
    private readonly Func<RepeatEntry, ScriptValue?> keyOf;
    private readonly Func<RepeatItem, ChildSegment> build;
    private Dictionary<string, RepeatItem> items = [];

    /// <summary>
    /// Gets the live items by key.
    /// </summary>
    public IReadOnlyDictionary<string, RepeatItem> Items => items;

    /// <summary>
    /// Brings the items in line with the entries: keeps items whose key is still present, creates the new ones, removes the rest, and orders the segments like the entries.
    /// </summary>
    /// <param name="entries">The entries in display order.</param>
    public void Reconcile(IReadOnlyList<RepeatEntry> entries)
    {
        Dictionary<string, RepeatItem> next = [];
        List<ChildSegment> order = [];
        foreach (RepeatEntry entry in entries)
        {
            ScriptValue keyValue = keyOf(entry) ?? new IntegerValue(entry.Index);
            string key = keyValue.TypeName + ":" + keyValue.ToText();
            for (int duplicate = 2; next.ContainsKey(key); duplicate++)
            {
                key = keyValue.TypeName + ":" + keyValue.ToText() + "#" + duplicate;
            }

            if (items.TryGetValue(key, out RepeatItem? existing))
            {
                existing.ItemCell.Assign(entry.Item);
                existing.IndexCell.Assign(new IntegerValue(entry.Index));
                existing.PositionCell.Assign(new IntegerValue(entry.Shown));
                next[key] = existing;
                items.Remove(key);
                order.Add(existing.Content);
                continue;
            }

            RepeatItem created = Create(key, keyValue, entry);
            next[key] = created;
            order.Add(created.Content);
        }

        foreach (RepeatItem stale in items.Values)
        {
            stale.Lifetime.Dispose();
            lifetime.Remove(stale.Lifetime);
        }

        items = next;
        Reset(order);
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        foreach (RepeatItem item in items.Values)
        {
            item.Lifetime.Dispose();
        }

        items.Clear();
    }

    private RepeatItem Create(string key, ScriptValue keyValue, RepeatEntry entry)
    {
        IScriptScope itemScope = scope.CreateChild();
        IStateCell itemCell = graph.CreateState(itemName ?? "item", entry.Item);
        IStateCell indexCell = graph.CreateState(indexName ?? "index", new IntegerValue(entry.Index));
        IStateCell positionCell = graph.CreateState("position", new IntegerValue(entry.Shown));
        Declare(itemScope, itemName, itemCell);
        Declare(itemScope, indexName, indexCell);
        BuildLifetime itemLifetime = new(window);
        lifetime.Add(itemLifetime);
        RepeatItem item = new() { Key = key, KeyValue = keyValue, ItemCell = itemCell, IndexCell = indexCell, PositionCell = positionCell, Scope = itemScope, Lifetime = itemLifetime };
        item.Content = build(item);
        return item;
    }

    private void Declare(IScriptScope target, string? name, IStateCell cell)
    {
        if (name is null)
        {
            return;
        }

        Variable variable = new(name, VariableKind.Let);
        variable.Attach(cell);
        target.Add(variable);
    }
}
