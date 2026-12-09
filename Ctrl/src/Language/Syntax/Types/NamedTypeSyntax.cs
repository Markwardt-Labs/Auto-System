namespace Markwardt.ControlScript;

/// <summary>
/// A type name with an optional type argument and nullable marker.
/// </summary>
internal sealed record NamedTypeSyntax : TypeSyntax
{
    /// <summary>
    /// The possibly dotted type name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The type argument of `List&lt;T&gt;`, if any.
    /// </summary>
    public TypeSyntax? Argument { get; init; }

    /// <summary>
    /// True when followed by `?`.
    /// </summary>
    public bool IsNullable { get; init; }
}
