namespace Markwardt.ControlScript;

/// <summary>
/// Syntax the interpreter runs for compiled code, and where compiled code goes on when it ends with <c>return</c>, <c>break</c> or <c>continue</c>.
/// </summary>
internal sealed class FlowSite
{
    /// <summary>
    /// Gets the statement to execute.
    /// </summary>
    public required StatementSyntax Statement { get; init; }

    /// <summary>
    /// Gets where the type the value is expected to have comes from.
    /// </summary>
    public Expectation? Expected { get; init; }

    /// <summary>
    /// Gets or sets where a <c>return</c> goes on.
    /// </summary>
    public int Return { get; set; } = -1;

    /// <summary>
    /// Gets or sets where a <c>break</c> goes on.
    /// </summary>
    public int Break { get; set; } = -1;

    /// <summary>
    /// Gets or sets where a <c>continue</c> goes on.
    /// </summary>
    public int Continue { get; set; } = -1;
}
