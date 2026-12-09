namespace Markwardt.ControlScript;

/// <summary>
/// A window template: parameters, the <c>hidden</c> flag and the body nodes.
/// </summary>
internal sealed record WindowDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Window";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required WindowSyntax Syntax { get; init; }
}
