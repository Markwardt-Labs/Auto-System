namespace Markwardt.ControlScript;

/// <summary>
/// One call of a compiled function on a <see cref="Machine"/>.
/// </summary>
internal sealed class Activation
{
    /// <summary>
    /// Gets or sets the function being run.
    /// </summary>
    public ScriptFunction Function { get; set; } = null!;

    /// <summary>
    /// Gets or sets its compiled body.
    /// </summary>
    public CompiledBody Code { get; set; } = null!;

    /// <summary>
    /// Gets or sets the next instruction.
    /// </summary>
    public int Next { get; set; }

    /// <summary>
    /// Gets or sets where its registers start.
    /// </summary>
    public int Registers { get; set; }

    /// <summary>
    /// Gets or sets where its cells start.
    /// </summary>
    public int Cells { get; set; }

    /// <summary>
    /// Gets or sets where its iterators start.
    /// </summary>
    public int Iterators { get; set; }

    /// <summary>
    /// Gets or sets the caller's register, counted from the start of all registers, that takes the result.
    /// </summary>
    public int Result { get; set; }

    /// <summary>
    /// Gets or sets the current scope.
    /// </summary>
    public IScriptScope Scope { get; set; } = null!;

    /// <summary>
    /// Gets or sets the declared return type.
    /// </summary>
    public ScriptType? ReturnType { get; set; }

    /// <summary>
    /// Gets or sets the frame that built-ins and stack traces see, once something needed it.
    /// </summary>
    public ExecutionFrame? Frame { get; set; }

    /// <summary>
    /// Gets the source of the instruction being run.
    /// </summary>
    public SourceSpan Span => Next == 0 ? Function.Span : Code.Spans[Next - 1] ?? Function.Span;
}
