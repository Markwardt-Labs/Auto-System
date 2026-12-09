namespace Markwardt.ControlScript;

/// <summary>
/// The script side of one scene node: its event handlers, the write-back of its two-way bindings, the script values its properties currently hold, and the hooks of its widget.
/// </summary>
/// <param name="node">The scene node.</param>
/// <param name="info">The widget, or <see langword="null" /> for a window root.</param>
/// <param name="scope">The scope the node's body is evaluated in.</param>
internal sealed class NodeBehavior(SceneNode node, UiWidgetInfo? info, IScriptScope scope)
{
    private readonly Dictionary<string, List<IScriptCallable>> handlers = [];
    private readonly object gate = new();
    private int realizePending;

    /// <summary>
    /// Gets the scene node.
    /// </summary>
    public SceneNode Node { get; } = node;

    /// <summary>
    /// Gets the widget, or <see langword="null" /> for a window root.
    /// </summary>
    public UiWidgetInfo? Info { get; } = info;

    /// <summary>
    /// Gets the scope the node's body is evaluated in.
    /// </summary>
    public IScriptScope Scope { get; } = scope;

    /// <summary>
    /// Gets whether bubbling events stop at this node, so handlers of its ancestors do not see them.
    /// </summary>
    public bool StopsBubbling { get; init; }

    /// <summary>
    /// Gets or sets the key of the repeated item that produced the node, for indexing a node set; <see langword="null" /> outside repeated content.
    /// </summary>
    public ScriptValue? RepeatKey { get; set; }

    /// <summary>
    /// Gets the write-back of each two-way property, which assigns the user's value to the bound target.
    /// </summary>
    public ConcurrentDictionary<string, Func<ScriptValue, ValueTask>> WriteBack { get; } = new();

    /// <summary>
    /// Gets the script values the node's properties currently hold, which refs read.
    /// </summary>
    public ConcurrentDictionary<string, ScriptValue> Values { get; } = new();

    /// <summary>
    /// Gets or sets the hook that redraws a canvas, or <see langword="null" />.
    /// </summary>
    public Action? Redraw { get; set; }

    /// <summary>
    /// Gets or sets the size a canvas was last drawn for.
    /// </summary>
    public (double Width, double Height) DrawSize { get; set; }

    /// <summary>
    /// Gets or sets the rows of a virtualized list or table that exist as nodes right now.
    /// </summary>
    public RealizedRange Realized { get; set; } = new(0, 32);

    /// <summary>
    /// Gets or sets the hook that makes a virtualized list or table build the rows of a range, or <see langword="null" />. It must run on the scheduler.
    /// </summary>
    public Action<RealizedRange>? Realize { get; set; }

    /// <summary>
    /// Gets or sets the hook that applies a table or list selection requested by the user, or <see langword="null" />.
    /// </summary>
    public Func<int, ValueTask>? Select { get; set; }

    /// <summary>
    /// Gets or sets the hook that sorts a table by a column, or <see langword="null" />.
    /// </summary>
    public Func<int, ValueTask>? Sort { get; set; }

    /// <summary>
    /// Gets or sets the hook that applies an item picked in a dropdown and returns the value it stands for, or <see langword="null" />.
    /// </summary>
    public Func<int, ValueTask<ScriptValue?>>? Pick { get; set; }

    /// <summary>
    /// Gets or sets the cell template of a table column, or <see langword="null" />.
    /// </summary>
    public TemplateSyntax? Template { get; set; }

    /// <summary>
    /// Gets or sets the frame the node's body was built in, which a table uses to build the cells of a column.
    /// </summary>
    public BuildFrame? Frame { get; set; }

    /// <summary>
    /// Claims the right to send a request for other rows to the scheduler, so a tick does not send one again before the first ran.
    /// </summary>
    /// <returns>True when no request was on its way.</returns>
    public bool BeginRealize()
        => Interlocked.CompareExchange(ref realizePending, 1, 0) == 0;

    /// <summary>
    /// Tells that the request for other rows ran.
    /// </summary>
    public void EndRealize()
        => Volatile.Write(ref realizePending, 0);

    /// <summary>
    /// Adds a handler for an event.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <param name="handler">The handler.</param>
    public void AddHandler(string eventName, IScriptCallable handler)
    {
        lock (gate)
        {
            if (!handlers.TryGetValue(eventName, out List<IScriptCallable>? list))
            {
                list = [];
                handlers[eventName] = list;
            }

            list.Add(handler);
        }
    }

    /// <summary>
    /// Gets the handlers of an event.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>A snapshot of the handlers.</returns>
    public IReadOnlyList<IScriptCallable> HandlersFor(string eventName)
    {
        lock (gate)
        {
            return handlers.TryGetValue(eventName, out List<IScriptCallable>? list) ? [.. list] : [];
        }
    }

    /// <summary>
    /// Determines whether any handler is registered for an event.
    /// </summary>
    /// <param name="eventName">The event name.</param>
    /// <returns>True when there is one.</returns>
    public bool HasHandler(string eventName)
        => HandlersFor(eventName).Count > 0;
}
