namespace Markwardt.ControlScript;

/// <summary>
/// A style, named or tied to a widget kind.
/// </summary>
internal sealed record StyleDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Style";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required StyleSyntax Syntax { get; init; }
}
