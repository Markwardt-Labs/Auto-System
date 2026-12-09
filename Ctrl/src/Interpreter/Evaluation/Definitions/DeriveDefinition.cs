namespace Markwardt.ControlScript;

/// <summary>
/// A top-level <c>derive</c> declaration and the variable that holds its reactive cell once initialized.
/// </summary>
internal sealed record DeriveDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Derive";

    /// <summary>
    /// Gets the declaration.
    /// </summary>
    public required DeriveDeclarationSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the variable bound to the derived value.
    /// </summary>
    public required Variable Variable { get; init; }
}
