namespace Markwardt.ControlScript;

/// <summary>
/// One D-Bus message: its header fields and its typed body.
/// </summary>
internal sealed record DbusMessage
{
    /// <summary>
    /// Gets the message type.
    /// </summary>
    public required DbusMessageKind Kind { get; init; }

    /// <summary>
    /// Gets the serial the sender gave the message.
    /// </summary>
    public uint Serial { get; init; }

    /// <summary>
    /// Gets the flags byte.
    /// </summary>
    public byte Flags { get; init; }

    /// <summary>
    /// Gets the serial of the call this message answers, or <see langword="null" />.
    /// </summary>
    public uint? ReplySerial { get; init; }

    /// <summary>
    /// Gets the destination name, or <see langword="null" />.
    /// </summary>
    public string? Destination { get; init; }

    /// <summary>
    /// Gets the sender's unique name, or <see langword="null" />.
    /// </summary>
    public string? Sender { get; init; }

    /// <summary>
    /// Gets the object path, or <see langword="null" />.
    /// </summary>
    public string? Path { get; init; }

    /// <summary>
    /// Gets the interface, or <see langword="null" />.
    /// </summary>
    public string? Interface { get; init; }

    /// <summary>
    /// Gets the member name, or <see langword="null" />.
    /// </summary>
    public string? Member { get; init; }

    /// <summary>
    /// Gets the error name of an error reply, or <see langword="null" />.
    /// </summary>
    public string? ErrorName { get; init; }

    /// <summary>
    /// Gets the body signature.
    /// </summary>
    public string Signature => string.Concat(Body.Select(value => value.Signature));

    /// <summary>
    /// Gets the body values.
    /// </summary>
    public IReadOnlyList<DbusValue> Body { get; init; } = [];
}
