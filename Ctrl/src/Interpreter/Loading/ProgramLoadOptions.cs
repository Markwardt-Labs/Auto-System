namespace Markwardt.ControlScript;

/// <summary>
/// What a program needs from its host when it is loaded.
/// </summary>
internal sealed record ProgramLoadOptions
{
    /// <summary>
    /// Gets the factory behind <c>state</c>, <c>derive</c>, <c>effect</c>, <c>Untrack</c> and <c>OnCleanup</c>.
    /// </summary>
    public required IReactiveFactory Reactive { get; init; }

    /// <summary>
    /// Gets the strings the instance was started with, the global <c>arguments</c> that <c>Main</c> parameters are bound from.
    /// </summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>
    /// Gets the folder that <c>lib:</c> imports resolve in, or <see langword="null" /> to make <c>lib:</c> imports an error.
    /// </summary>
    public string? LibraryDirectory { get; init; }

    /// <summary>
    /// Gets the mask that <c>Dump</c> consults, or <see langword="null" /> for a default one that tracks the program's <c>secret</c> states.
    /// </summary>
    public ISecretMask? SecretMask { get; init; }

    /// <summary>
    /// Gets the program name shown in usage text, or <see langword="null" /> for the entry file name without its extension.
    /// </summary>
    public string? ProgramName { get; init; }

    /// <summary>
    /// Gets the storage behind <c>persisted</c> and <c>shared</c> states, or <see langword="null" /> to treat them as ordinary states.
    /// </summary>
    public IStateStore? StateStore { get; init; }

    /// <summary>
    /// Gets the earlier version's states to carry over (hot reload), or <see langword="null" /> for a first load.
    /// </summary>
    public IStateHandoff? Handoff { get; init; }

    /// <summary>
    /// Gets the policies that enforce <c>@Debounced</c> on the program's functions, or <see langword="null" /> to leave the annotation as metadata.
    /// </summary>
    public IFunctionPolicies? Policies { get; init; }

    /// <summary>
    /// Gets what tells code that never suspends to end, or <see langword="null" /> when only cancellation ends it.
    /// </summary>
    public IExecutionInterrupt? Interrupt { get; init; }

    /// <summary>
    /// Gets whether function bodies are compiled to bytecode before they run. Without it the interpreter runs them, with the same results.
    /// </summary>
    public bool Compiles { get; init; } = true;
}
