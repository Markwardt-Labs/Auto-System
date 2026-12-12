namespace Markwardt.ControlScript;

/// <summary>
/// A loop being compiled: where <c>break</c> and <c>continue</c> go.
/// </summary>
internal sealed class BytecodeLoop
{
    /// <summary>
    /// Gets how many scopes are entered outside the loop's body.
    /// </summary>
    public required int Scopes { get; init; }

    /// <summary>
    /// Gets where the loop sits among the loops and <c>try</c> statements being compiled, so that leaving them can go from the innermost out.
    /// </summary>
    public required int Order { get; init; }

    /// <summary>
    /// Gets the iterator of a <c>for</c> loop, or -1.
    /// </summary>
    public required int Iterator { get; init; }

    /// <summary>
    /// Gets the jumps that leave the loop.
    /// </summary>
    public List<int> Breaks { get; } = [];

    /// <summary>
    /// Gets the jumps that start the next round.
    /// </summary>
    public List<int> Continues { get; } = [];
}
