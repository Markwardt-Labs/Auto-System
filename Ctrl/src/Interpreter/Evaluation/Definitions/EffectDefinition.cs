namespace Markwardt.ControlScript;

/// <summary>
/// A top-level <c>effect</c>, created when the program initializes.
/// </summary>
internal sealed record EffectDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Effect";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required EffectSyntax Syntax { get; init; }
}
