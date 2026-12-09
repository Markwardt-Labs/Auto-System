namespace Markwardt.ControlScript;

/// <summary>
/// A member access or named argument whose owner the analyzer could not determine, so it might refer to a script field or parameter.
/// </summary>
internal sealed record UncertainUse
{
    /// <summary>
    /// Gets the member or argument name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the span of the name.
    /// </summary>
    public required SourceSpan Span { get; init; }
}
