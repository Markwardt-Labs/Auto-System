namespace Markwardt.ControlScript;

/// <summary>
/// A service with its restart policy and body.
/// </summary>
internal sealed record ServiceDefinition : Definition
{
    /// <inheritdoc />
    public override string KindName => "Service";

    /// <summary>
    /// Gets the declaration, which the runtime layer instantiates.
    /// </summary>
    public required ServiceSyntax Syntax { get; init; }
}
