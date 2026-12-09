namespace Markwardt.ControlScript;

/// <summary>
/// What one run of a canvas <c>Draw</c> handler recorded. It is a new value every run, so the binding that produced it always applies it.
/// </summary>
/// <param name="commands">The recorded commands.</param>
internal sealed class CanvasResult(IReadOnlyList<CanvasCommand> commands) : HandleValue
{
    /// <inheritdoc />
    public override string TypeName => "Canvas";

    /// <summary>
    /// Gets the recorded commands.
    /// </summary>
    public IReadOnlyList<CanvasCommand> Commands { get; } = commands;
}
