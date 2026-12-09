namespace Markwardt.ControlScript;

/// <summary>
/// A test body that only <c>ctrl test</c> runs.
/// </summary>
internal sealed record TestDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Test";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required TestSyntax Syntax { get; init; }
}
