namespace Markwardt.ControlScript;

/// <summary>
/// An `on` event handler, at instance level or in a node body.
/// </summary>
internal sealed record HandlerSyntax : StatementSyntax
{
    /// <summary>
    /// The event name.
    /// </summary>
    public required string EventName { get; init; }

    /// <summary>
    /// The parameters.
    /// </summary>
    public IReadOnlyList<ParameterSyntax> Parameters { get; init; } = [];

    /// <summary>
    /// The handler body.
    /// </summary>
    public required BodySyntax Body { get; init; }
}
