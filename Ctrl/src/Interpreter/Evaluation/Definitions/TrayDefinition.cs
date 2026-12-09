namespace Markwardt.ControlScript;

/// <summary>
/// A tray icon with its menu nodes.
/// </summary>
internal sealed record TrayDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Tray";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required TraySyntax Syntax { get; init; }
}
