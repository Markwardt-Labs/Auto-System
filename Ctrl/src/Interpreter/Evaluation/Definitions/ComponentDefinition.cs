namespace Markwardt.ControlScript;

/// <summary>
/// A component: parameters and the body nodes.
/// </summary>
internal sealed record ComponentDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Component";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required ComponentSyntax Syntax { get; init; }
}
