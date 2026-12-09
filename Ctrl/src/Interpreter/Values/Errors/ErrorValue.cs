namespace Markwardt.ControlScript;

/// <summary>
/// An error value with a kind (a member of <c>ErrorKind</c> or of any script enumeration), a message, data and a stack trace filled when thrown. Compared by identity.
/// </summary>
/// <param name="kind">The kind.</param>
/// <param name="message">The message.</param>
/// <param name="data">The attached data, or <see langword="null" /> for none.</param>
internal sealed class ErrorValue(EnumerationMember kind, string message, ScriptValue? data = null) : ScriptValue
{
    /// <summary>
    /// Gets the kind.
    /// </summary>
    public EnumerationMember Kind { get; } = kind;

    /// <summary>
    /// Gets the message.
    /// </summary>
    public string Message { get; } = message;

    /// <summary>
    /// Gets the attached data.
    /// </summary>
    public ScriptValue Data { get; } = data ?? NullValue.Instance;

    /// <summary>
    /// Gets the stack trace frames, innermost first, filled by the interpreter when the error is thrown.
    /// </summary>
    public ListValue StackTrace { get; } = new();

    /// <inheritdoc />
    public override string TypeName => "Error";

    /// <inheritdoc />
    public override string ToText()
        => $"{Kind.Name}: {Message}";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => ReferenceEquals(this, other);

    /// <inheritdoc />
    public override int ValueHash()
        => RuntimeHelpers.GetHashCode(this);

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
    {
        builder.Append("Error(");
        Kind.DescribeInto(builder, visiting);
        builder.Append(", ").Append(StringValue.Quote(Message));
        if (Data is not NullValue)
        {
            builder.Append(", ");
            Data.DescribeInto(builder, visiting);
        }

        builder.Append(')');
    }
}
