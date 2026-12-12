namespace Markwardt.ControlScript;

/// <summary>
/// A function body compiled to bytecode. It depends on the syntax only, so every function made from the same declaration shares it.
/// </summary>
internal sealed record CompiledBody
{
    /// <summary>
    /// Gets the parameters it was compiled for.
    /// </summary>
    public required IReadOnlyList<ParameterSyntax> Parameters { get; init; }

    /// <summary>
    /// Gets the instructions.
    /// </summary>
    public required Instruction[] Instructions { get; init; }

    /// <summary>
    /// Gets, for each instruction, the source it stands for in stack traces, or <see langword="null" /> for the declaration itself.
    /// </summary>
    public required SourceSpan?[] Spans { get; init; }

    /// <summary>
    /// Gets how many registers an activation needs. The first ones receive the arguments.
    /// </summary>
    public required int Registers { get; init; }

    /// <summary>
    /// Gets how many variable cells an activation needs.
    /// </summary>
    public required int Cells { get; init; }

    /// <summary>
    /// Gets how many iterators an activation needs.
    /// </summary>
    public required int Iterators { get; init; }

    /// <summary>
    /// Gets the regions an error is caught in, the innermost first.
    /// </summary>
    public required IReadOnlyList<TryRegion> Regions { get; init; }

    /// <summary>
    /// Gets whether the body declares variables that closures or the interpreter see, so an activation needs a scope of its own.
    /// </summary>
    public required bool NeedsScope { get; init; }
}
