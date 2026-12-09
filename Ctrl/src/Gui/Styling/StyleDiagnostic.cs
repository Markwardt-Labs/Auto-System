namespace Markwardt.ControlScript;

/// <summary>
/// A problem found in the styling of a scene.
/// </summary>
internal sealed record StyleDiagnostic
{
    /// <summary>
    /// Gets the diagnostic code (<c>E0416</c>).
    /// </summary>
    public required string Code { get; init; }

    /// <summary>
    /// Gets the message.
    /// </summary>
    public required string Message { get; init; }

    /// <summary>
    /// Gets the name or kind of the node, or the name of the style, that the problem is in.
    /// </summary>
    public required string Subject { get; init; }

    /// <summary>
    /// Gets the names that would have been valid, such as the parts of the widget.
    /// </summary>
    public IReadOnlyList<string> Candidates { get; init; } = [];
}
