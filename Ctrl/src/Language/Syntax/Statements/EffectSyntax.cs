namespace Markwardt.ControlScript;

/// <summary>
/// An `effect` that reruns when the states it reads change.
/// </summary>
internal sealed record EffectSyntax : StatementSyntax
{
    /// <summary>
    /// The effect body.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
