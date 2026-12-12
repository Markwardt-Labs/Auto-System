namespace Markwardt.ControlScript;

/// <summary>
/// The shape of the arguments of one call in compiled code.
/// </summary>
internal sealed record CallSite
{
    /// <summary>
    /// Gets how many arguments there are.
    /// </summary>
    public required int Count { get; init; }

    /// <summary>
    /// Gets the name of each argument, <see langword="null" /> for a positional one, or <see langword="null" /> when all are positional.
    /// </summary>
    public required IReadOnlyList<string?>? Names { get; init; }

    /// <summary>
    /// Gets the method name of a method call, or how the callee reads in errors.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the register that holds the member of a type being called, for a method call.
    /// </summary>
    public int Member { get; init; }

    /// <summary>
    /// Gets or sets the built-in this place called last, so that the next call on the same kind of receiver does not look it up again. It is checked against the receiver before it is used.
    /// </summary>
    public BuiltinFunction? Builtin { get; set; }
}
