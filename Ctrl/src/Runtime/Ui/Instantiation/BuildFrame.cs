namespace Markwardt.ControlScript;

/// <summary>
/// The context nodes are built in: the window, the scope their expressions are evaluated in, the names they register, what owns them, and the slot content a component passes down.
/// </summary>
internal sealed record BuildFrame
{
    /// <summary>
    /// Gets the window being built.
    /// </summary>
    public required IWindowInstance Window { get; init; }

    /// <summary>
    /// Gets the scope expressions are evaluated in.
    /// </summary>
    public required IScriptScope Scope { get; init; }

    /// <summary>
    /// Gets the scope that receives the variables of node names: the body scope of the window or component.
    /// </summary>
    public required IScriptScope NameOwner { get; init; }

    /// <summary>
    /// Gets the names of the window or component instance.
    /// </summary>
    public required NameScope Names { get; init; }

    /// <summary>
    /// Gets what owns the bindings and nodes built in this frame.
    /// </summary>
    public required BuildLifetime Lifetime { get; init; }

    /// <summary>
    /// Gets the directory of the module the nodes are declared in, which relative image paths resolve against.
    /// </summary>
    public required string ModuleDirectory { get; init; }

    /// <summary>
    /// Gets the structural position of the nodes being built, with the keys of repeated content, which identifies component instances across hot reloads.
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>
    /// Gets whether the frame is inside repeated content, where a name labels many nodes.
    /// </summary>
    public bool Repeated { get; init; }

    /// <summary>
    /// Gets the key of the repeated item the frame builds, or <see langword="null" />.
    /// </summary>
    public ScriptValue? RepeatKey { get; init; }

    /// <summary>
    /// Gets the runtime header strip placed first in the window root, or <see langword="null" /> for none.
    /// </summary>
    public SceneNode? Header { get; init; }

    /// <summary>
    /// Gets the guard of the element being built, which shows an error placeholder when one of its bindings fails, or <see langword="null" /> at the window root.
    /// </summary>
    public NodeGuard? Guard { get; init; }

    /// <summary>
    /// Gets the content a component usage passes to the slots of the component, by slot name with an empty name for the unnamed slot, or <see langword="null" /> outside a component.
    /// </summary>
    public IReadOnlyDictionary<string, SlotContent>? Slots { get; init; }

    /// <summary>
    /// Gets how many components the nodes being built are nested inside.
    /// </summary>
    public int Depth { get; init; }
}
