namespace Markwardt.ControlScript;

/// <summary>
/// A method, property or signal of an introspected interface.
/// </summary>
internal sealed record DbusMemberInfo
{
    /// <summary>
    /// Gets the member name.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>
    /// Gets the signature of the input arguments of a method, of the arguments of a signal, or of the type of a property.
    /// </summary>
    public string Signature { get; init; } = string.Empty;

    /// <summary>
    /// Gets the signature of the values a method returns.
    /// </summary>
    public string OutSignature { get; init; } = string.Empty;

    /// <summary>
    /// Gets the access of a property: <c>read</c>, <c>write</c> or <c>readwrite</c>.
    /// </summary>
    public string Access { get; init; } = string.Empty;
}
