namespace Markwardt.ControlScript;

/// <summary>
/// An enumeration declaration and the enumeration type created from it.
/// </summary>
internal sealed record EnumerationDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Enumeration";

    /// <summary>
    /// Gets the declaration.
    /// </summary>
    public required EnumerationSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the enumeration type.
    /// </summary>
    public required EnumerationType Type { get; init; }
}
