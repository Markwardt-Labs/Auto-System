namespace Markwardt.ControlScript;

/// <summary>
/// An immutable top-level definition: its syntax and the environment it was defined in. The runtime and GUI layers instantiate windows, timers and the rest from these.
/// </summary>
internal abstract record Definition
{
    /// <summary>
    /// Gets the declared name; empty for items without one (<c>on</c> handlers, type styles, effects).
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the path of the module that declares it.
    /// </summary>
    public required string ModulePath { get; init; }

    /// <summary>
    /// Gets the module scope the definition was declared in, which its body is evaluated in.
    /// </summary>
    public required IScriptScope Scope { get; init; }

    /// <summary>
    /// Gets whether other modules may not import it.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// Gets the doc comment, or <see langword="null" />.
    /// </summary>
    public string? Documentation { get; init; }

    /// <summary>
    /// Gets where the definition is declared.
    /// </summary>
    public required SourceSpan Span { get; init; }

    /// <summary>
    /// Gets the kind of definition as a word (<c>Function</c>, <c>Window</c>, ...).
    /// </summary>
    public abstract string KindName { get; }
}
