namespace Markwardt.ControlScript;

/// <summary>
/// A `service` entity.
/// </summary>
internal sealed record ServiceSyntax : StatementSyntax
{
    /// <summary>
    /// True when marked `private`.
    /// </summary>
    public bool IsPrivate { get; init; }

    /// <summary>
    /// The service name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// True when a `restart` clause is written.
    /// </summary>
    public bool HasRestart { get; init; }

    /// <summary>
    /// The restart delay, if written after `restart`.
    /// </summary>
    public ExpressionSyntax? RestartDelay { get; init; }

    /// <summary>
    /// The service body.
    /// </summary>
    public required BodySyntax Body { get; init; }

    /// <summary>
    /// The doc comment lines attached to the entity.
    /// </summary>
    public string? Documentation { get; init; }
}
