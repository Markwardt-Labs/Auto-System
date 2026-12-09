namespace Markwardt.ControlScript;

/// <summary>
/// A block being compiled: the names it declares and what to release when it ends.
/// </summary>
internal sealed class BytecodeBlock
{
    /// <summary>
    /// Gets the names declared in the block.
    /// </summary>
    public Dictionary<string, CompiledLocal> Locals { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Gets whether the block has a scope of its own when it runs.
    /// </summary>
    public required bool HasScope { get; init; }

    /// <summary>
    /// Gets the first register the block may use.
    /// </summary>
    public required int Registers { get; init; }

    /// <summary>
    /// Gets the first cell the block may use.
    /// </summary>
    public required int Cells { get; init; }
}
