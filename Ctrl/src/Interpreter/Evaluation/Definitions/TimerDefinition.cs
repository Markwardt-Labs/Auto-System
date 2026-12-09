namespace Markwardt.ControlScript;

/// <summary>
/// A timer with its interval expression and body.
/// </summary>
internal sealed record TimerDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Timer";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required TimerSyntax Syntax { get; init; }
}
