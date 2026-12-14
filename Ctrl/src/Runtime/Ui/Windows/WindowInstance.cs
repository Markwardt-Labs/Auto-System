namespace Markwardt.ControlScript;

/// <summary>
/// One live window of an instance: the scene tree built from a window definition, the script side of its nodes, its names, shortcuts, errors and the handle scripts hold.
/// </summary>
internal interface IWindowInstance : IDisposable
{
    /// <summary>
    /// Occurs after the window closed.
    /// </summary>
    event Action<IWindowInstance>? Closed;

    /// <summary>
    /// Gets the number that identifies the window among the instance's windows.
    /// </summary>
    int Identifier { get; }

    /// <summary>
    /// Gets the definition the window was created from.
    /// </summary>
    WindowDefinition Definition { get; }

    /// <summary>
    /// Gets the scene root, a window node.
    /// </summary>
    SceneNode Root { get; }

    /// <summary>
    /// Gets the scope of the window body, where its states, functions, names and <c>thisWindow</c> live.
    /// </summary>
    IScriptScope Scope { get; }

    /// <summary>
    /// Gets the queue that carries scene mutations to the UI thread.
    /// </summary>
    ISceneUpdateQueue Updates { get; }

    /// <summary>
    /// Gets the handle scripts hold.
    /// </summary>
    WindowHandle Handle { get; }

    /// <summary>
    /// Gets the names of the nodes of the window.
    /// </summary>
    NameScope Names { get; }

    /// <summary>
    /// Gets the current script values of the window properties.
    /// </summary>
    ConcurrentDictionary<string, ScriptValue> Values { get; }

    /// <summary>
    /// Gets the shortcuts of the window and its menu items.
    /// </summary>
    IReadOnlyList<ShortcutBinding> Shortcuts { get; }

    /// <summary>
    /// Gets the body scopes of the component instances the window shows.
    /// </summary>
    IReadOnlyList<IScriptScope> ComponentScopes { get; }

    /// <summary>
    /// Gets the behaviors of every node.
    /// </summary>
    IReadOnlyList<NodeBehavior> Behaviors { get; }

    /// <summary>
    /// Gets the errors that handlers and bindings of the window reported.
    /// </summary>
    IReadOnlyList<UiError> Errors { get; }

    /// <summary>
    /// Gets the notice bar of the window, where failed event handlers are shown until the user dismisses them.
    /// </summary>
    IWindowNotices Notices { get; }

    /// <summary>
    /// Gets or sets the platform side of the window, or <see langword="null" /> before it is shown.
    /// </summary>
    IWindowSurface? Surface { get; set; }

    /// <summary>
    /// Gets the current title.
    /// </summary>
    string Title { get; }

    /// <summary>
    /// Gets whether the window is open.
    /// </summary>
    bool IsOpen { get; }

    /// <summary>
    /// Gets or sets the window that owns this one (a dialog's parent), or <see langword="null" />.
    /// </summary>
    IWindowInstance? Parent { get; set; }

    /// <summary>
    /// Finds the behavior of a node.
    /// </summary>
    /// <param name="node">The node.</param>
    /// <returns>The behavior, or <see langword="null" />.</returns>
    NodeBehavior? FindBehavior(SceneNode node);

    /// <summary>
    /// Adds the behavior of a node.
    /// </summary>
    /// <param name="behavior">The behavior.</param>
    void Register(NodeBehavior behavior);

    /// <summary>
    /// Gets or sets the bounds of what the window may hold.
    /// </summary>
    BuildLimits Limits { get; set; }

    /// <summary>
    /// Takes one element of the window's budget.
    /// </summary>
    /// <exception cref="ScriptException">The window already holds as many elements as it may.</exception>
    void ReserveElement();

    /// <summary>
    /// Returns elements to the window's budget.
    /// </summary>
    /// <param name="count">How many were removed.</param>
    void ReleaseElements(int count);

    /// <summary>
    /// Forgets the behaviors of removed nodes.
    /// </summary>
    /// <param name="nodes">The removed nodes.</param>
    void Unregister(IEnumerable<SceneNode> nodes);

    /// <summary>
    /// Remembers the body scope of a component instance until the instance is removed.
    /// </summary>
    /// <param name="scope">The scope.</param>
    /// <returns>Forgets the scope when disposed.</returns>
    IDisposable TrackComponent(IScriptScope scope);

    /// <summary>
    /// Adds a shortcut.
    /// </summary>
    /// <param name="shortcut">The shortcut.</param>
    void AddShortcut(ShortcutBinding shortcut);

    /// <summary>
    /// Removes a shortcut, as when the part of the tree that declared it goes away.
    /// </summary>
    /// <param name="shortcut">The shortcut.</param>
    void RemoveShortcut(ShortcutBinding shortcut);

    /// <summary>
    /// Shows a dismissible notice in the notice bar of the window.
    /// </summary>
    /// <param name="source">What failed.</param>
    /// <param name="message">The message.</param>
    void ShowNotice(string source, string message);

    /// <summary>
    /// Records an error for display.
    /// </summary>
    /// <param name="source">What failed.</param>
    /// <param name="error">The error.</param>
    void RecordError(string source, Exception error);

    /// <summary>
    /// Registers something to dispose when the window closes: bindings, effects and timers of the window body.
    /// </summary>
    /// <param name="resource">The resource.</param>
    void AddCleanup(IDisposable resource);

    /// <summary>
    /// Closes the window through its <c>Close</c> handlers.
    /// </summary>
    /// <param name="result">The result for <c>Wait()</c>.</param>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>True when the window closed.</returns>
    ValueTask<bool> Close(ScriptValue? result = null, CancellationToken cancellation = default);

    /// <summary>
    /// Makes the window carry on from one it replaces in a hot reload: the handles of the earlier window refer to this one, and those waiting for it get the result of this one. Closing the earlier window afterwards wakes nobody.
    /// </summary>
    /// <param name="predecessor">The window being replaced.</param>
    void Adopt(IWindowInstance predecessor);

    /// <summary>
    /// Waits until the window closes and yields its result.
    /// </summary>
    /// <param name="cancellation">Cancels the wait.</param>
    /// <returns>The result passed to <c>Close</c>, or <see langword="null" />.</returns>
    ValueTask<ScriptValue> Wait(CancellationToken cancellation = default);

    /// <summary>
    /// Marks the window closed, wakes waiters and releases its bindings.
    /// </summary>
    /// <param name="result">The result.</param>
    void Complete(ScriptValue? result);
}

/// <inheritdoc />
internal sealed class WindowInstance : IWindowInstance
{
    /// <summary>
    /// Creates a window instance whose tree is still to be built.
    /// </summary>
    /// <param name="identifier">The number that identifies the window.</param>
    /// <param name="definition">The definition.</param>
    /// <param name="root">The scene root.</param>
    /// <param name="scope">The scope of the body.</param>
    /// <param name="closer">Closes the window for its handle.</param>
    /// <param name="updates">The scene update queue.</param>
    /// <param name="graph">Refuses a wait inside a binding, or <see langword="null" /> outside an instance.</param>
    public WindowInstance(int identifier, WindowDefinition definition, SceneNode root, IScriptScope scope, IWindowCloser closer, ISceneUpdateQueue updates, IReactiveGraph? graph = null)
    {
        this.graph = graph;
        Identifier = identifier;
        Definition = definition;
        Root = root;
        Scope = scope;
        this.closer = closer;
        Updates = updates;
        Handle = new WindowHandle(this);
        completion.Add(Handle);
        Notices = new WindowNotices(this);
    }

    private readonly IWindowCloser closer;
    private readonly ConditionalWeakTable<SceneNode, NodeBehavior> behaviorTable = new();
    private readonly List<NodeBehavior> behaviors = [];
    private readonly List<IScriptScope> components = [];
    private readonly List<ShortcutBinding> shortcuts = [];
    private readonly List<UiError> errors = [];
    private readonly List<IDisposable> cleanups = [];
    private readonly IReactiveGraph? graph;
    private IWindowCompletion completion = new WindowCompletion();
    private bool closed;
    private bool replaced;
    private readonly object gate = new();
    private int elementCount;

    /// <inheritdoc />
    public event Action<IWindowInstance>? Closed;

    /// <inheritdoc />
    public int Identifier { get; }

    /// <inheritdoc />
    public WindowDefinition Definition { get; }

    /// <inheritdoc />
    public SceneNode Root { get; }

    /// <inheritdoc />
    public IScriptScope Scope { get; }

    /// <inheritdoc />
    public ISceneUpdateQueue Updates { get; }

    /// <inheritdoc />
    public WindowHandle Handle { get; }

    /// <inheritdoc />
    public NameScope Names { get; } = new();

    /// <inheritdoc />
    public ConcurrentDictionary<string, ScriptValue> Values { get; } = new();

    /// <inheritdoc />
    public BuildLimits Limits { get; set; } = new();

    /// <inheritdoc />
    public IReadOnlyList<ShortcutBinding> Shortcuts
    {
        get
        {
            lock (gate)
            {
                return [.. shortcuts];
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<IScriptScope> ComponentScopes
    {
        get
        {
            lock (gate)
            {
                return [.. components];
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<NodeBehavior> Behaviors
    {
        get
        {
            lock (gate)
            {
                return [.. behaviors];
            }
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<UiError> Errors
    {
        get
        {
            lock (gate)
            {
                return [.. errors];
            }
        }
    }

    /// <inheritdoc />
    public IWindowNotices Notices { get; }

    /// <inheritdoc />
    public IWindowSurface? Surface { get; set; }

    /// <inheritdoc />
    public string Title => Values.TryGetValue("Title", out ScriptValue? title) && title is TextValue text && !string.IsNullOrWhiteSpace(text.Text) ? text.Text : Path.GetFileNameWithoutExtension(Definition.ModulePath);

    /// <inheritdoc />
    public bool IsOpen => !Volatile.Read(ref closed);

    /// <inheritdoc />
    public IWindowInstance? Parent { get; set; }

    /// <inheritdoc />
    public NodeBehavior? FindBehavior(SceneNode node)
        => behaviorTable.TryGetValue(node, out NodeBehavior? behavior) ? behavior : null;

    /// <inheritdoc />
    public void Register(NodeBehavior behavior)
    {
        behaviorTable.AddOrUpdate(behavior.Node, behavior);
        lock (gate)
        {
            behaviors.Add(behavior);
        }
    }

    /// <inheritdoc />
    public void ReserveElement()
    {
        lock (gate)
        {
            if (elementCount >= Limits.MaximumElements)
            {
                throw Limits.Exceeded($"The window {Handle.Name} would hold more than {Limits.MaximumElements} widgets and components. A component that uses itself needs an 'if', 'for' or 'match' that ends the recursion, and long lists belong in a ListView or TableView, which build only the visible rows");
            }

            elementCount++;
        }
    }

    /// <inheritdoc />
    public void ReleaseElements(int count)
    {
        lock (gate)
        {
            elementCount -= count;
        }
    }

    /// <inheritdoc />
    public void Unregister(IEnumerable<SceneNode> nodes)
    {
        HashSet<SceneNode> set = new(nodes, ReferenceEqualityComparer.Instance);
        lock (gate)
        {
            behaviors.RemoveAll(behavior => set.Contains(behavior.Node));
            shortcuts.RemoveAll(shortcut => set.Contains(shortcut.Owner));
        }

        Names.Unregister(set);
        foreach (SceneNode node in set)
        {
            behaviorTable.Remove(node);
        }
    }

    /// <inheritdoc />
    public IDisposable TrackComponent(IScriptScope scope)
    {
        lock (gate)
        {
            components.Add(scope);
        }

        return new ActionDisposable(() =>
        {
            lock (gate)
            {
                components.Remove(scope);
            }
        });
    }

    /// <inheritdoc />
    public void AddShortcut(ShortcutBinding shortcut)
    {
        lock (gate)
        {
            shortcuts.Add(shortcut);
        }
    }

    /// <inheritdoc />
    public void RemoveShortcut(ShortcutBinding shortcut)
    {
        lock (gate)
        {
            shortcuts.Remove(shortcut);
        }
    }

    /// <inheritdoc />
    public void RecordError(string source, Exception error)
    {
        lock (gate)
        {
            errors.Add(new UiError { Source = source, Message = error is ScriptException script ? script.Error.Message : error.Message });
        }
    }

    /// <inheritdoc />
    public void ShowNotice(string source, string message)
        => Notices.Show(source, message);

    /// <inheritdoc />
    public void AddCleanup(IDisposable resource)
    {
        lock (gate)
        {
            cleanups.Add(resource);
        }
    }

    /// <inheritdoc />
    public ValueTask<bool> Close(ScriptValue? result = null, CancellationToken cancellation = default)
        => closer.Close(this, result, false, cancellation);

    /// <inheritdoc />
    public ValueTask<ScriptValue> Wait(CancellationToken cancellation = default)
    {
        graph?.EnsureMaySuspend("Wait");
        return completion.Wait(cancellation);
    }

    /// <inheritdoc />
    public void Adopt(IWindowInstance predecessor)
    {
        if (predecessor is not WindowInstance earlier || ReferenceEquals(earlier, this))
        {
            return;
        }

        IWindowCompletion carried = earlier.completion;
        earlier.replaced = true;
        carried.Add(Handle);
        completion = carried;
        carried.Retarget(this);
    }

    /// <inheritdoc />
    public void Complete(ScriptValue? result)
    {
        lock (gate)
        {
            if (closed)
            {
                return;
            }

            closed = true;
        }

        Dispose();
        Closed?.Invoke(this);
        if (!replaced)
        {
            completion.Complete(result ?? NullValue.Instance);
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        IDisposable[] resources;
        lock (gate)
        {
            resources = [.. cleanups];
            cleanups.Clear();
        }

        foreach (IDisposable resource in resources)
        {
            resource.Dispose();
        }
    }
}
