namespace Markwardt.ControlScript;

/// <summary>
/// One node of the retained scene tree: a widget with properties, style blocks, children, interaction state and the layout result. The model is plain data and knows nothing of the language.
/// </summary>
internal sealed class SceneNode
{
    /// <summary>
    /// Initializes a node.
    /// </summary>
    /// <param name="key">The identity of the node among its siblings, stable across updates.</param>
    /// <param name="kind">The widget kind.</param>
    public SceneNode(string key, SceneWidgetKind kind)
    {
        Key = key;
        Kind = kind;
        Properties = new SceneProperties(Invalidate);
    }

    private readonly List<SceneNode> children = [];

    private readonly Dictionary<SceneState, SceneProperties> stateStyles = [];

    private readonly Dictionary<string, ScenePartBlock> partStyles = [];

    private bool dirty = true;

    /// <summary>
    /// Gets the identity among siblings, used to patch a tree.
    /// </summary>
    public string Key { get; }

    /// <summary>
    /// Gets the widget kind.
    /// </summary>
    public SceneWidgetKind Kind { get; }

    /// <summary>
    /// Gets or sets the name used by refs, inspection and input (<c>AddButton</c>).
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Gets or sets the primary text: the content of a Text, the label of a Button, CheckBox, Switch or MenuItem, the title of a Tab or Menu, the header of a TableColumn, the display text of a ListItem or TableCell without children.
    /// </summary>
    public string? Text
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Invalidate();
            }
        }
    }

    /// <summary>
    /// Gets or sets the tooltip text.
    /// </summary>
    public string? Tooltip { get; set; }

    /// <summary>
    /// Gets the widget properties and the node's own style properties.
    /// </summary>
    public SceneProperties Properties { get; }

    /// <summary>
    /// Gets the styles applied in order, later entries winning.
    /// </summary>
    public IList<SceneStyle> Styles { get; } = new List<SceneStyle>();

    /// <summary>
    /// Gets the node's own state blocks.
    /// </summary>
    public IReadOnlyDictionary<SceneState, SceneProperties> StateStyles => stateStyles;

    /// <summary>
    /// Gets the node's own part blocks by part name (<c>Thumb</c>).
    /// </summary>
    public IReadOnlyDictionary<string, ScenePartBlock> PartStyles => partStyles;

    /// <summary>
    /// Gets the type styles declared in the body of the window or component this node is the root of, which apply to the node and its descendants.
    /// </summary>
    public IList<SceneStyle> LocalStyles { get; } = new List<SceneStyle>();

    /// <summary>
    /// Gets or sets the components this node is the root of, innermost first: a component whose root is another component's usage gives the node both.
    /// </summary>
    public IReadOnlyList<SceneComponent> Components { get; set; } = [];

    /// <summary>
    /// Gets or sets the name of the outermost component this node is the root of, or null. Setting it replaces <see cref="Components" /> with a component of no particular module.
    /// </summary>
    public string? ComponentName
    {
        get => Components.Count == 0 ? null : Components[^1].Name;
        set => Components = value is null ? [] : [new SceneComponent { Name = value }];
    }

    /// <summary>
    /// Gets or sets a value indicating whether the node is a drag region that moves an undecorated window (<c>WindowDrag</c>).
    /// </summary>
    public bool WindowDrag { get; set; }

    /// <summary>
    /// Gets or sets the window button of a title bar that the pointer is over, or null.
    /// </summary>
    public SceneWindowButton? HoveredButton { get; set; }

    /// <summary>
    /// Gets or sets the window button of a title bar that the pointer is pressed on, or null.
    /// </summary>
    public SceneWindowButton? PressedButton { get; set; }

    /// <summary>
    /// Gets the parent node, or null for a root.
    /// </summary>
    public SceneNode? Parent { get; private set; }

    /// <summary>
    /// Gets the children in tree order.
    /// </summary>
    public IReadOnlyList<SceneNode> Children => children;

    /// <summary>
    /// Gets the recorded drawing of a canvas.
    /// </summary>
    public IReadOnlyList<CanvasCommand> CanvasCommands
    {
        get;
        private set;
    } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the node takes part in layout and rendering.
    /// </summary>
    public bool Visible
    {
        get;
        set
        {
            if (field != value)
            {
                field = value;
                Invalidate();
            }
        }
    } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the node accepts interaction.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether the Selected state is active.
    /// </summary>
    public bool Selected { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the pointer is over the node or one of its descendants.
    /// </summary>
    public bool Hovered { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the pointer is pressed on the node or one of its descendants.
    /// </summary>
    public bool Pressed { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the node has keyboard focus.
    /// </summary>
    public bool Focused { get; set; }

    /// <summary>
    /// Gets or sets whether the node can take focus, or null for the default of its widget kind.
    /// </summary>
    public bool? Focusable { get; set; }

    /// <summary>
    /// Gets a value indicating whether the node takes typed and composed text itself, although it is not a text widget (a canvas with a <c>TextInput</c> handler), so it also keeps the Tab key.
    /// </summary>
    public bool AcceptsText => Properties.Get("AcceptsText", false);

    /// <summary>
    /// Gets or sets the explicit focus order, or null for tree order.
    /// </summary>
    public int? TabIndex { get; set; }

    /// <summary>
    /// Gets or sets the horizontal scroll offset.
    /// </summary>
    public double ScrollX { get; set; }

    /// <summary>
    /// Gets or sets the vertical scroll offset.
    /// </summary>
    public double ScrollY { get; set; }

    /// <summary>
    /// Gets or sets the resolved style.
    /// </summary>
    public ComputedStyle Computed { get; set; } = new();

    /// <summary>
    /// Gets or sets a value indicating whether the last layout placed the node.
    /// </summary>
    public bool IsLaidOut { get; set; }

    /// <summary>
    /// Gets or sets the border box relative to the parent's border box origin.
    /// </summary>
    public SceneRect Frame { get; set; }

    /// <summary>
    /// Gets or sets the border box in window coordinates.
    /// </summary>
    public SceneRect Bounds { get; set; }

    /// <summary>
    /// Gets or sets the size of the scrollable content of a scroll container, list or table.
    /// </summary>
    public SceneSize ContentSize { get; set; }

    /// <summary>
    /// Gets or sets the resolved column widths of a table.
    /// </summary>
    public IReadOnlyList<double> ColumnWidths { get; set; } = [];

    /// <summary>
    /// Gets a value indicating whether the node or a descendant changed since the last layout.
    /// </summary>
    public bool IsDirty => dirty;

    /// <summary>
    /// Gets a value indicating whether the widget kind takes keyboard focus unless <see cref="Focusable" /> says otherwise.
    /// </summary>
    public bool IsFocusable => Focusable ?? Kind is SceneWidgetKind.Button or SceneWidgetKind.Input or SceneWidgetKind.TextArea or SceneWidgetKind.CheckBox or SceneWidgetKind.Switch or SceneWidgetKind.Slider or SceneWidgetKind.Dropdown or SceneWidgetKind.DatePicker or SceneWidgetKind.ListView or SceneWidgetKind.TableView or SceneWidgetKind.TabView;

    /// <summary>
    /// Gets the root of the tree this node belongs to.
    /// </summary>
    public SceneNode Root => Parent is null ? this : Parent.Root;

    /// <summary>
    /// Gets the children ordered for painting (back to front): by <c>StackOrder</c>, then tree order, with a menu bar always last.
    /// </summary>
    public IEnumerable<SceneNode> PaintOrder => children
        .Select((child, index) => (child, index))
        .OrderBy(entry => entry.child.Kind == SceneWidgetKind.MenuBar ? 1 : 0)
        .ThenBy(entry => entry.child.Computed.StackOrder)
        .ThenBy(entry => entry.index)
        .Select(entry => entry.child);

    /// <summary>
    /// Gets the properties of one of the node's own state blocks, creating it when missing.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>The block properties.</returns>
    public SceneProperties StateStyle(SceneState state)
    {
        if (!stateStyles.TryGetValue(state, out SceneProperties? properties))
        {
            properties = new SceneProperties(Invalidate);
            stateStyles[state] = properties;
        }

        return properties;
    }

    /// <summary>
    /// Removes one of the node's own state blocks.
    /// </summary>
    /// <param name="state">The state.</param>
    public void RemoveStateStyle(SceneState state)
    {
        if (stateStyles.Remove(state))
        {
            Invalidate();
        }
    }

    /// <summary>
    /// Gets one of the node's own part blocks, creating it when missing.
    /// </summary>
    /// <param name="name">The part name.</param>
    /// <returns>The block.</returns>
    public ScenePartBlock PartStyle(string name)
    {
        if (!partStyles.TryGetValue(name, out ScenePartBlock? block))
        {
            block = new ScenePartBlock(Invalidate);
            partStyles[name] = block;
        }

        return block;
    }

    /// <summary>
    /// Removes one of the node's own part blocks.
    /// </summary>
    /// <param name="name">The part name.</param>
    public void RemovePartStyle(string name)
    {
        if (partStyles.Remove(name))
        {
            Invalidate();
        }
    }

    /// <summary>
    /// Replaces the recorded drawing of a canvas.
    /// </summary>
    /// <param name="commands">The commands in drawing order.</param>
    public void SetCanvasCommands(IEnumerable<CanvasCommand> commands)
    {
        CanvasCommands = [.. commands];
        Invalidate();
    }

    /// <summary>
    /// Appends a child.
    /// </summary>
    /// <param name="child">The child, which must have no parent.</param>
    /// <exception cref="InvalidOperationException">The child already has a parent, or a sibling has the same key.</exception>
    public void AddChild(SceneNode child)
        => InsertChild(children.Count, child);

    /// <summary>
    /// Inserts a child at an index.
    /// </summary>
    /// <param name="index">The position among the children.</param>
    /// <param name="child">The child, which must have no parent.</param>
    /// <exception cref="InvalidOperationException">The child already has a parent, or a sibling has the same key.</exception>
    public void InsertChild(int index, SceneNode child)
    {
        if (child.Parent is not null)
        {
            throw new InvalidOperationException($"Node '{child.Key}' already has a parent.");
        }

        if (children.Any(existing => existing.Key == child.Key))
        {
            throw new InvalidOperationException($"A sibling with the key '{child.Key}' already exists.");
        }

        child.Parent = this;
        children.Insert(index, child);
        Invalidate();
    }

    /// <summary>
    /// Removes a child.
    /// </summary>
    /// <param name="child">The child.</param>
    /// <returns>True when it was a child of this node.</returns>
    public bool RemoveChild(SceneNode child)
    {
        if (!children.Remove(child))
        {
            return false;
        }

        child.Parent = null;
        Invalidate();
        return true;
    }

    /// <summary>
    /// Moves a child to another index.
    /// </summary>
    /// <param name="child">The child.</param>
    /// <param name="index">The new index.</param>
    public void MoveChild(SceneNode child, int index)
    {
        if (children.Remove(child))
        {
            children.Insert(Math.Clamp(index, 0, children.Count), child);
            Invalidate();
        }
    }

    /// <summary>
    /// Removes every child.
    /// </summary>
    public void ClearChildren()
    {
        foreach (SceneNode child in children)
        {
            child.Parent = null;
        }

        children.Clear();
        Invalidate();
    }

    /// <summary>
    /// Finds a direct child by key.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>The child, or null.</returns>
    public SceneNode? Child(string key)
        => children.FirstOrDefault(child => child.Key == key);

    /// <summary>
    /// Finds a descendant by the keys of the nodes on the way down.
    /// </summary>
    /// <param name="keys">The keys, starting with a child of this node.</param>
    /// <returns>The node, or null.</returns>
    public SceneNode? FindByKeyPath(params IEnumerable<string> keys)
    {
        SceneNode? current = this;
        foreach (string key in keys)
        {
            current = current?.Child(key);
        }

        return current;
    }

    /// <summary>
    /// Enumerates this node and every descendant in tree order.
    /// </summary>
    /// <returns>The nodes.</returns>
    public IEnumerable<SceneNode> Descendants()
    {
        yield return this;
        foreach (SceneNode child in children)
        {
            foreach (SceneNode node in child.Descendants())
            {
                yield return node;
            }
        }
    }

    /// <summary>
    /// Determines whether the node is this node or lies below it.
    /// </summary>
    /// <param name="node">The node to test.</param>
    /// <returns>True when <paramref name="node" /> is this node or a descendant.</returns>
    public bool Contains(SceneNode node)
    {
        for (SceneNode? current = node; current is not null; current = current.Parent)
        {
            if (current == this)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Marks the node and its ancestors as needing layout.
    /// </summary>
    public void Invalidate()
    {
        for (SceneNode? current = this; current is not null && !current.dirty; current = current.Parent)
        {
            current.dirty = true;
        }

        dirty = true;
    }

    /// <summary>
    /// Clears the dirty mark of this node and every descendant.
    /// </summary>
    public void MarkClean()
    {
        dirty = false;
        foreach (SceneNode child in children)
        {
            child.MarkClean();
        }
    }

    /// <summary>
    /// Determines whether a state block is active for the node.
    /// </summary>
    /// <param name="state">The state.</param>
    /// <returns>True while the state holds.</returns>
    public bool IsStateActive(SceneState state)
        => state switch
        {
            SceneState.Hover => Hovered && Enabled,
            SceneState.Pressed => Pressed && Enabled,
            SceneState.Focused => Focused,
            SceneState.Disabled => !Enabled,
            _ => Selected,
        };
}

/// <summary>
/// Convenience accessors over the property bag of a <see cref="SceneNode" />.
/// </summary>
internal static class SceneNodeExtensions
{
    extension(SceneNode node)
    {
        /// <summary>
        /// Gets a value indicating whether the node and every ancestor is visible and was placed by the last layout, so the user can see and reach it.
        /// </summary>
        public bool IsReachable
        {
            get
            {
                for (SceneNode? current = node; current is not null; current = current.Parent)
                {
                    if (!current.Visible || !current.IsLaidOut)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// Gets the number of items of a virtualized list or table: the <c>ItemCount</c> property, else the size of <c>Items</c>, else the number of realized rows.
        /// </summary>
        public int ItemCount => node.Properties.TryGet("ItemCount", out object? count) && count is not null
            ? Convert.ToInt32(count, System.Globalization.CultureInfo.InvariantCulture)
            : node.Properties.TryGet("Items", out object? items) && items is System.Collections.ICollection collection
                ? collection.Count
                : node.Children.Count(child => child.Kind is SceneWidgetKind.ListItem or SceneWidgetKind.TableRow);

        /// <summary>
        /// Gets the height of one row of a list (<c>ItemHeight</c>) or table (<c>RowHeight</c>).
        /// </summary>
        /// <param name="fallback">The height when the property is missing.</param>
        /// <returns>The row height.</returns>
        public double GetRowHeight(double fallback)
            => node.Properties.Get(node.Kind == SceneWidgetKind.ListView ? "ItemHeight" : "RowHeight", fallback);

        /// <summary>
        /// Gets the index of a realized row among the items, from its <c>Index</c> property.
        /// </summary>
        /// <param name="fallback">The index when the property is missing.</param>
        /// <returns>The item index.</returns>
        public int GetRowIndex(int fallback)
            => node.Properties.Get("Index", fallback);

        /// <summary>
        /// Computes which item rows a virtualized list or table needs to realize for the current scroll offset.
        /// </summary>
        /// <param name="viewportHeight">The height of the visible row area.</param>
        /// <param name="rowHeight">The height of one row.</param>
        /// <param name="overscan">Extra rows to realize before and after the visible ones.</param>
        /// <returns>The first index and the number of rows, which is zero when the list is empty.</returns>
        public (int First, int Count) GetVisibleRange(double viewportHeight, double rowHeight, int overscan = 1)
        {
            int total = node.ItemCount;
            if (total == 0 || rowHeight <= 0)
            {
                return (0, 0);
            }

            int first = Math.Max(0, (int)Math.Floor(node.ScrollY / rowHeight) - overscan);
            int last = Math.Min(total - 1, (int)Math.Ceiling((node.ScrollY + viewportHeight) / rowHeight) + overscan - 1);
            return (first, Math.Max(0, last - first + 1));
        }
    }
}
