namespace Markwardt.ControlScript;

/// <summary>
/// A top-level <c>state</c> declaration and the variable that holds its reactive cell once initialized.
/// </summary>
internal sealed record StateDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "State";

    /// <summary>
    /// Gets the declaration.
    /// </summary>
    public required StateDeclarationSyntax Syntax { get; init; }

    /// <summary>
    /// Gets the variable bound to the state.
    /// </summary>
    public required Variable Variable { get; init; }
}
