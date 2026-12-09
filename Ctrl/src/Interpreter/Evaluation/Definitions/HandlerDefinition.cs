namespace Markwardt.ControlScript;

/// <summary>
/// An instance-level <c>on</c> handler.
/// </summary>
internal sealed record HandlerDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Handler";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required HandlerSyntax Syntax { get; init; }
}
