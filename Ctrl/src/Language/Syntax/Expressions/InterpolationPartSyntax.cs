namespace Markwardt.ControlScript;

/// <summary>
/// An interpolated `{expression}` inside a string or command literal.
/// </summary>
internal sealed record InterpolationPartSyntax : StringPartSyntax
{
    /// <summary>
    /// The interpolated expression.
    /// </summary>
    public required ExpressionSyntax Expression { get; init; }

    /// <summary>
    /// True for `{!expression}` in a command literal, which is not quoted.
    /// </summary>
    public bool IsRaw { get; init; }
}
