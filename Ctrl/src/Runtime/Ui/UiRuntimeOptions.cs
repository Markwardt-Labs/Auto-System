namespace Markwardt.ControlScript;

/// <summary>
/// What the UI runtime of one instance is built from.
/// </summary>
internal sealed record UiRuntimeOptions
{
    /// <summary>
    /// Gets the loaded program whose windows, styles and themes the runtime brings to life.
    /// </summary>
    public required IScriptProgram Program { get; init; }

    /// <summary>
    /// Gets the scheduler of the instance.
    /// </summary>
    public required IInstanceScheduler Scheduler { get; init; }

    /// <summary>
    /// Gets the reactive graph of the instance, the same one the program was loaded with.
    /// </summary>
    public required IReactiveGraph Graph { get; init; }

    /// <summary>
    /// Gets the value operations.
    /// </summary>
    public required IValueOperations Operations { get; init; }

    /// <summary>
    /// Gets the window host that owns the platform.
    /// </summary>
    public required IWindowHost Host { get; init; }

    /// <summary>
    /// Gets the GUI foundation services.
    /// </summary>
    public required GuiServices Services { get; init; }

    /// <summary>
    /// Gets the context of the instance, whose permission gate the clipboard functions consult.
    /// </summary>
    public required IInstanceContext Context { get; init; }

    /// <summary>
    /// Gets the text of the runtime header strip drawn at the top of every script window (the instance name and file), or <see langword="null" /> for no strip.
    /// </summary>
    public string? InstanceLabel { get; init; }

    /// <summary>
    /// Gets the test that tells whether an approval is pending, or <see langword="null" /> for never.
    /// </summary>
    public Func<bool>? ApprovalPending { get; init; }

    /// <summary>
    /// Gets the function that makes the instance current (its host context and its UI runtime, through their accessors) for the flow of one handler task, or <see langword="null" /> when the host does that elsewhere. Event handlers start on the UI thread, which has no ambient instance.
    /// </summary>
    public Func<IDisposable>? EnterInstance { get; init; }

    /// <summary>
    /// Gets the notifier, or <see langword="null" /> for a <see cref="MemoryNotifier"/>.
    /// </summary>
    public INotifier? Notifier { get; init; }

    /// <summary>
    /// Gets the bounds of what each window may hold.
    /// </summary>
    public BuildLimits Limits { get; init; } = new();
}
