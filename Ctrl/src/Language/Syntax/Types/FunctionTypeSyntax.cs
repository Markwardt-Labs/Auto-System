namespace Markwardt.ControlScript;

/// <summary>
/// A function type `Function(A, B) -> R`. The plain type `Function`, which accepts any function, is a <see cref="NamedTypeSyntax" />.
/// </summary>
internal sealed record FunctionTypeSyntax : TypeSyntax
{
    /// <summary>
    /// The types of the arguments a caller passes, in order.
    /// </summary>
    public required IReadOnlyList<TypeSyntax> Parameters { get; init; }

    /// <summary>
    /// The type after `->`, including any `?` and `|` written after it, or null when the result is not constrained.
    /// </summary>
    public TypeSyntax? ReturnType { get; init; }

    /// <summary>
    /// True when followed by `?`, which is only possible without a return type.
    /// </summary>
    public bool IsNullable { get; init; }
}
