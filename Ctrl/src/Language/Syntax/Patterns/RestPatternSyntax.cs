namespace Markwardt.ControlScript;

/// <summary>
/// A `...name` rest item of a list pattern.
/// </summary>
internal sealed record RestPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The name that receives the rest.
    /// </summary>
    public required string Name { get; init; }
}
