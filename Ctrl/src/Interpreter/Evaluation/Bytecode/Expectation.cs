namespace Markwardt.ControlScript;

/// <summary>
/// Describes, for the machine to work out when it needs it, the type an expression is expected to have.
/// </summary>
internal sealed record Expectation
{
    /// <summary>
    /// Gets what the expected type comes from.
    /// </summary>
    public required ExpectationKind Kind { get; init; }

    /// <summary>
    /// Gets the annotation, for <see cref="ExpectationKind.Type" />.
    /// </summary>
    public TypeSyntax? Type { get; init; }

    /// <summary>
    /// Gets whether the type a callback is expected to return counts, for <see cref="ExpectationKind.Result" />.
    /// </summary>
    public bool IncludesCallback { get; init; }

    /// <summary>
    /// Gets the expectation an element belongs to, for <see cref="ExpectationKind.Element" />.
    /// </summary>
    public Expectation? Parent { get; init; }

    /// <summary>
    /// Gets the register of the member, the callee, the receiver or the record, or the cell of the variable.
    /// </summary>
    public int Register { get; init; }

    /// <summary>
    /// Gets the register of the prepared method of a call on a type, or -1 when the call is not a method call.
    /// </summary>
    public int Method { get; init; } = -1;

    /// <summary>
    /// Gets the name of the method, the callee or the field.
    /// </summary>
    public string Name { get; init; } = string.Empty;

    /// <summary>
    /// Gets the place of a positional argument, or -1 for a named one, or -2 when it follows from the arguments gathered so far.
    /// </summary>
    public int Position { get; init; }

    /// <summary>
    /// Gets the name of a named argument.
    /// </summary>
    public string? Argument { get; init; }

    /// <summary>
    /// Gets the hidden slot of the arguments gathered so far, for a position of -2.
    /// </summary>
    public int Builder { get; init; }
}
