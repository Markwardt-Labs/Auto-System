namespace Markwardt.ControlScript;

/// <summary>
/// A `test` entity.
/// </summary>
internal sealed record TestSyntax : StatementSyntax
{
    /// <summary>
    /// The test name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// The test body.
    /// </summary>
    public required BodySyntax Body { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
