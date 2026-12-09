namespace Markwardt.ControlScript;

/// <summary>
/// A parenthesized type `(T)` or `(T)?`.
/// </summary>
internal sealed record GroupTypeSyntax : TypeSyntax
{
    /// <summary>
    /// The type between the parentheses.
    /// </summary>
    public required TypeSyntax Inner { get; init; }

    /// <summary>
    /// True when the closing parenthesis is followed by `?`.
    /// </summary>
    public bool IsNullable { get; init; }
}
