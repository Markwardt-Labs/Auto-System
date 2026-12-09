namespace Markwardt.ControlScript;

/// <summary>
/// An argument of a call or node line.
/// </summary>
internal sealed record ArgumentSyntax : SyntaxNode
{
    /// <summary>
    /// The argument name for `name: value`, or null for a positional argument.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// The value. A spread argument has a `SpreadSyntax` value.
    /// </summary>
    public required ExpressionSyntax Value { get; init; }

    /// <summary>
    /// True for a bare name in a `Map(...)` call, written as shorthand for `name: name`; `Name` is then set to that name.
    /// </summary>
    public bool IsShorthand { get; init; }
}
