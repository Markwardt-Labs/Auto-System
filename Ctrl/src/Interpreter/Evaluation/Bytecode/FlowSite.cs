namespace Markwardt.ControlScript;

/// <summary>
/// Syntax the interpreter runs for compiled code, and where compiled code goes on when it ends with <c>return</c>, <c>break</c> or <c>continue</c>.
/// </summary>
internal sealed class FlowSite
{
    /// <summary>
    /// Gets the statement to execute, or <see langword="null" /> when <see cref="Expression"/> is evaluated.
    /// </summary>
    public StatementSyntax? Statement { get; init; }

    /// <summary>
    /// Gets the expression to evaluate.
    /// </summary>
    public ExpressionSyntax? Expression { get; init; }

    /// <summary>
    /// Gets the annotation the expression's value is expected to have.
    /// </summary>
    public TypeSyntax? Expected { get; init; }

    /// <summary>
    /// Gets whether the statement gives the function's result, so the return type is expected of it.
    /// </summary>
    public bool IsResult { get; init; }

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
