namespace Markwardt.ControlScript;

/// <summary>
/// An immutable sequence of bytes.
/// </summary>
internal sealed class BytesValue : ScriptValue
{
    /// <summary>
    /// Creates a bytes value holding a copy of the data.
    /// </summary>
    /// <param name="data">The bytes to copy.</param>
    public BytesValue(ReadOnlySpan<byte> data)
        => this.data = data.ToArray();

    private readonly byte[] data;

    /// <summary>
    /// Gets the bytes.
    /// </summary>
    public ReadOnlyMemory<byte> Data => data;

    /// <summary>
    /// Gets the number of bytes.
    /// </summary>
    public int Length => data.Length;

    /// <inheritdoc />
    public override string TypeName => "Bytes";

    /// <inheritdoc />
    public override bool ValueEquals(ScriptValue other)
        => other is BytesValue bytes && bytes.data.AsSpan().SequenceEqual(data);

    /// <inheritdoc />
    public override int ValueHash()
    {
        HashCode hash = new();
        hash.AddBytes(data);
        return hash.ToHashCode();
    }

    /// <inheritdoc />
    internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
    {
        builder.Append("Bytes(").Append(Convert.ToHexString(data.AsSpan(0, Math.Min(data.Length, 32))).ToLowerInvariant());
        builder.Append(data.Length > 32 ? "..." : string.Empty).Append(')');
    }
}
