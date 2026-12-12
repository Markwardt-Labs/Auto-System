namespace Markwardt.ControlScript;

/// <summary>
/// A <c>try</c> statement being compiled: what leaving it has to run, and the stretches of code it does not protect.
/// </summary>
internal sealed class BytecodeTry
{
    /// <summary>
    /// Gets where the statement sits among the loops and <c>try</c> statements being compiled.
    /// </summary>
    public required int Order { get; init; }

    /// <summary>
    /// Gets the <c>finally</c> body, or <see langword="null" />.
    /// </summary>
    public required BodySyntax? Finally { get; init; }

    /// <summary>
    /// Gets how many blocks are open outside the statement, which are the only ones its <c>finally</c> body can see.
    /// </summary>
    public required int BlockDepth { get; init; }

    /// <summary>
    /// Gets the stretches of instructions inside the statement that run its <c>finally</c> body, which an error in them must not return to.
    /// </summary>
    public List<(int Start, int End)> Gaps { get; } = [];
}
