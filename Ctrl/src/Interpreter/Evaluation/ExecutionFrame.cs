namespace Markwardt.ControlScript;

/// <summary>
/// One activation of a function, handler, module or binding: its place in the call chain and where it currently is, for stack traces and the call depth limit.
/// </summary>
/// <param name="name">The name shown in stack traces.</param>
/// <param name="parent">The calling frame, or <see langword="null" /> for an entry point.</param>
/// <param name="returnType">The declared return type, or <see langword="null" />.</param>
/// <param name="cancellation">The token of the task the frame runs in.</param>
internal sealed class ExecutionFrame(string name, ExecutionFrame? parent, ScriptType? returnType = null, CancellationToken cancellation = default)
{
    /// <summary>
    /// Gets the name shown in stack traces.
    /// </summary>
    public string Name { get; } = name;

    /// <summary>
    /// Gets the calling frame.
    /// </summary>
    public ExecutionFrame? Parent { get; } = parent;

    /// <summary>
    /// Gets the depth of the frame, counting from the entry point.
    /// </summary>
    public int Depth { get; } = (parent?.Depth ?? 0) + 1;

    /// <summary>
    /// Gets the token of the task the frame runs in.
    /// </summary>
    public CancellationToken Cancellation { get; } = cancellation;

    /// <summary>
    /// Gets the declared return type used for <c>return</c> shorthands and the result check.
    /// </summary>
    public ScriptType? ReturnType { get; } = returnType;

    /// <summary>
    /// Gets or sets the source span of the statement or call being executed.
    /// </summary>
    public SourceSpan? Current { get; set; }

    /// <summary>
    /// Describes the frame for a stack trace.
    /// </summary>
    /// <returns>The text, such as <c>Parse (Main.ctrl:12:5)</c>.</returns>
    public string Describe()
        => Current is { } span ? $"{Name} ({span})" : Name;
}
