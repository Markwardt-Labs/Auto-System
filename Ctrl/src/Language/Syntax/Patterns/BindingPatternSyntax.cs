namespace Markwardt.ControlScript;

/// <summary>
/// A name that binds the matched value.
/// </summary>
internal sealed record BindingPatternSyntax : PatternSyntax
{
    /// <summary>
    /// The bound name.
    /// </summary>
    public required string Name { get; init; }
}
