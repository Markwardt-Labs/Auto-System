namespace Markwardt.ControlScript;

/// <summary>
/// Converts D-Bus messages to and from the wire format.
/// </summary>
internal interface IDbusCodec
{
    /// <summary>
    /// Encodes a message in little-endian wire format.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <returns>The complete message bytes.</returns>
    ReadOnlyMemory<byte> Encode(DbusMessage message);

    /// <summary>
    /// Decodes one complete message.
    /// </summary>
    /// <param name="bytes">The bytes of exactly one message.</param>
    /// <returns>The message.</returns>
    /// <exception cref="FormatException">The bytes are not a valid message.</exception>
    DbusMessage Decode(ReadOnlySpan<byte> bytes);

    /// <summary>
    /// Tells how many bytes the message that starts with a header prefix occupies.
    /// </summary>
    /// <param name="prefix">The first 16 bytes of the message.</param>
    /// <returns>The total length of the message.</returns>
    /// <exception cref="FormatException">The prefix is not a valid message start or the message is too large.</exception>
    int MessageLength(ReadOnlySpan<byte> prefix);
}

/// <inheritdoc />
internal sealed class DbusCodec : IDbusCodec
{
    private readonly int maximumLength = 64 * 1024 * 1024;

    private int Pad(int position, int alignment)
        => (position + alignment - 1) / alignment * alignment;

    private void WriteField(Writer writer, byte code, DbusValue value)
    {
        writer.Align(8);
        writer.Byte(code);
        writer.Value(DbusValue.Variant(value));
    }

    /// <inheritdoc />
    public ReadOnlyMemory<byte> Encode(DbusMessage message)
    {
        Writer body = new(0);
        foreach (DbusValue value in message.Body)
        {
            body.Value(value);
        }

        Writer fields = new(16);
        if (message.Path is not null)
        {
            WriteField(fields, 1, DbusValue.ObjectPath(message.Path));
        }

        if (message.Interface is not null)
        {
            WriteField(fields, 2, DbusValue.String(message.Interface));
        }

        if (message.Member is not null)
        {
            WriteField(fields, 3, DbusValue.String(message.Member));
        }

        if (message.ErrorName is not null)
        {
            WriteField(fields, 4, DbusValue.String(message.ErrorName));
        }

        if (message.ReplySerial is uint reply)
        {
            WriteField(fields, 5, DbusValue.UInt32(reply));
        }

        if (message.Destination is not null)
        {
            WriteField(fields, 6, DbusValue.String(message.Destination));
        }

        if (message.Sender is not null)
        {
            WriteField(fields, 7, DbusValue.String(message.Sender));
        }

        if (message.Body.Count > 0)
        {
            WriteField(fields, 8, DbusValue.TypeSignature(message.Signature));
        }

        ReadOnlyMemory<byte> fieldBytes = fields.Bytes;
        Writer output = new(0);
        output.Byte((byte)'l');
        output.Byte((byte)message.Kind);
        output.Byte(message.Flags);
        output.Byte(1);
        output.UInt32((uint)body.Length);
        output.UInt32(message.Serial);
        output.UInt32((uint)fieldBytes.Length);
        output.Raw(fieldBytes.Span);
        output.Align(8);
        output.Raw(body.Bytes.Span);
        return output.Bytes.Length > maximumLength ? throw new FormatException("The message is too large") : output.Bytes;
    }

    /// <inheritdoc />
    public int MessageLength(ReadOnlySpan<byte> prefix)
    {
        if (prefix.Length < 16 || prefix[0] is not ((byte)'l' or (byte)'B') || prefix[3] != 1)
        {
            throw new FormatException("Not a D-Bus message header");
        }

        bool little = prefix[0] == (byte)'l';
        long body = little ? BinaryPrimitives.ReadUInt32LittleEndian(prefix[4..]) : BinaryPrimitives.ReadUInt32BigEndian(prefix[4..]);
        long fields = little ? BinaryPrimitives.ReadUInt32LittleEndian(prefix[12..]) : BinaryPrimitives.ReadUInt32BigEndian(prefix[12..]);
        long total = Pad(16 + (int)Math.Min(fields, int.MaxValue / 2), 8) + body;
        return total > maximumLength ? throw new FormatException("The message is too large") : (int)total;
    }

    /// <inheritdoc />
    public DbusMessage Decode(ReadOnlySpan<byte> bytes)
    {
        int length = MessageLength(bytes);
        if (bytes.Length != length)
        {
            throw new FormatException("The message length does not match its header");
        }

        Reader reader = new(bytes.ToArray(), bytes[0] == (byte)'l');
        reader.Position = 1;
        DbusMessageKind kind = (DbusMessageKind)reader.ReadByte();
        byte flags = reader.ReadByte();
        reader.Position = 4;
        uint bodyLength = reader.ReadUInt32();
        uint serial = reader.ReadUInt32();
        uint fieldsLength = reader.ReadUInt32();
        int fieldsEnd = reader.Position + (int)fieldsLength;
        DbusMessage message = new() { Kind = kind, Flags = flags, Serial = serial };
        string signature = string.Empty;
        while (reader.Position < fieldsEnd)
        {
            reader.Align(8);
            byte code = reader.ReadByte();
            DbusValue field = reader.ReadValue("v").Items[0];
            switch (code)
            {
                case 1:
                    message = message with { Path = (string?)field.Scalar };
                    break;
                case 2:
                    message = message with { Interface = (string?)field.Scalar };
                    break;
                case 3:
                    message = message with { Member = (string?)field.Scalar };
                    break;
                case 4:
                    message = message with { ErrorName = (string?)field.Scalar };
                    break;
                case 5:
                    message = message with { ReplySerial = (uint?)field.Scalar };
                    break;
                case 6:
                    message = message with { Destination = (string?)field.Scalar };
                    break;
                case 7:
                    message = message with { Sender = (string?)field.Scalar };
                    break;
                case 8:
                    signature = (string?)field.Scalar ?? string.Empty;
                    break;
            }
        }

        reader.Position = fieldsEnd;
        reader.Align(8);
        List<DbusValue> values = [];
        foreach (string type in signature.SplitTypes())
        {
            values.Add(reader.ReadValue(type));
        }

        return message with { Body = values };
    }

    private sealed class Writer(int origin)
    {
        private readonly List<byte> buffer = [];

        /// <summary>
        /// Gets the number of bytes written.
        /// </summary>
        public int Length => buffer.Count;

        /// <summary>
        /// Gets a copy of the bytes written.
        /// </summary>
        public ReadOnlyMemory<byte> Bytes => buffer.ToArray();

        /// <summary>
        /// Pads with zero bytes to an alignment measured from the message start.
        /// </summary>
        public void Align(int alignment)
        {
            while ((origin + buffer.Count) % alignment != 0)
            {
                buffer.Add(0);
            }
        }

        /// <summary>
        /// Writes one byte.
        /// </summary>
        public void Byte(byte value)
            => buffer.Add(value);

        /// <summary>
        /// Writes bytes without alignment.
        /// </summary>
        public void Raw(ReadOnlySpan<byte> bytes)
            => buffer.AddRange(bytes);

        /// <summary>
        /// Writes an aligned little-endian unsigned 32-bit integer.
        /// </summary>
        public void UInt32(uint value)
        {
            Align(4);
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
            buffer.AddRange(bytes);
        }

        private void Text(string text, bool wide)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            if (wide)
            {
                UInt32((uint)bytes.Length);
            }
            else
            {
                Byte((byte)bytes.Length);
            }

            buffer.AddRange(bytes);
            buffer.Add(0);
        }

        /// <summary>
        /// Writes a typed value, aligned as the D-Bus specification requires.
        /// </summary>
        public void Value(DbusValue value)
        {
            string signature = value.Signature;
            switch (signature[0])
            {
                case 'y':
                    Byte((byte)value.Scalar!);
                    break;
                case 'b':
                    UInt32((bool)value.Scalar! ? 1u : 0u);
                    break;
                case 'n':
                    Align(2);
                    buffer.AddRange(BitConverter.GetBytes((short)value.Scalar!));
                    break;
                case 'q':
                    Align(2);
                    buffer.AddRange(BitConverter.GetBytes((ushort)value.Scalar!));
                    break;
                case 'i':
                    Align(4);
                    buffer.AddRange(BitConverter.GetBytes((int)value.Scalar!));
                    break;
                case 'u':
                    UInt32((uint)value.Scalar!);
                    break;
                case 'x':
                    Align(8);
                    buffer.AddRange(BitConverter.GetBytes((long)value.Scalar!));
                    break;
                case 't':
                    Align(8);
                    buffer.AddRange(BitConverter.GetBytes((ulong)value.Scalar!));
                    break;
                case 'd':
                    Align(8);
                    buffer.AddRange(BitConverter.GetBytes((double)value.Scalar!));
                    break;
                case 's':
                case 'o':
                    Align(4);
                    Text((string)value.Scalar!, true);
                    break;
                case 'g':
                    Text((string)value.Scalar!, false);
                    break;
                case 'v':
                    DbusValue inner = value.Items[0];
                    Text(inner.Signature, false);
                    Value(inner);
                    break;
                case '(':
                case '{':
                    Align(8);
                    foreach (DbusValue item in value.Items)
                    {
                        Value(item);
                    }

                    break;
                case 'a':
                    Array(value);
                    break;
                default:
                    throw new FormatException($"Cannot encode type '{signature}'");
            }
        }

        private void Array(DbusValue value)
        {
            string element = value.Signature[1..];
            UInt32(0);
            int lengthAt = buffer.Count - 4;
            Align(ElementAlignment(element[0]));
            int start = buffer.Count;
            foreach (DbusValue item in value.Items)
            {
                Value(item);
            }

            byte[] length = BitConverter.GetBytes((uint)(buffer.Count - start));
            for (int index = 0; index < 4; index++)
            {
                buffer[lengthAt + index] = length[index];
            }
        }

        private int ElementAlignment(char code)
            => code switch
            {
                'y' or 'g' or 'v' => 1,
                'n' or 'q' => 2,
                'b' or 'i' or 'u' or 's' or 'o' or 'a' => 4,
                _ => 8,
            };
    }

    private sealed class Reader(byte[] data, bool little)
    {
        /// <summary>
        /// Gets or sets the read position.
        /// </summary>
        public int Position { get; set; }

        private void Need(int count)
        {
            if (Position + count > data.Length)
            {
                throw new FormatException("The message is truncated");
            }
        }

        /// <summary>
        /// Skips to the next multiple of an alignment.
        /// </summary>
        public void Align(int alignment)
        {
            Position = (Position + alignment - 1) / alignment * alignment;
        }

        /// <summary>
        /// Reads one byte.
        /// </summary>
        public byte ReadByte()
        {
            Need(1);
            return data[Position++];
        }

        /// <summary>
        /// Reads an aligned unsigned 32-bit integer in the message byte order.
        /// </summary>
        public uint ReadUInt32()
        {
            Align(4);
            Need(4);
            uint value = little ? BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(Position)) : BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(Position));
            Position += 4;
            return value;
        }

        private string ReadText(bool wide)
        {
            int length = wide ? checked((int)ReadUInt32()) : ReadByte();
            Need(length + 1);
            string text = Encoding.UTF8.GetString(data, Position, length);
            Position += length + 1;
            return text;
        }

        /// <summary>
        /// Reads a value of one complete type.
        /// </summary>
        public DbusValue ReadValue(string signature)
        {
            char code = signature[0];
            switch (code)
            {
                case 'y':
                    return DbusValue.Byte(ReadByte());
                case 'b':
                    return DbusValue.Boolean(ReadUInt32() != 0);
                case 'n':
                    Align(2);
                    Need(2);
                    short signed16 = little ? BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(Position)) : BinaryPrimitives.ReadInt16BigEndian(data.AsSpan(Position));
                    Position += 2;
                    return DbusValue.Int16(signed16);
                case 'q':
                    Align(2);
                    Need(2);
                    ushort unsigned16 = little ? BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(Position)) : BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(Position));
                    Position += 2;
                    return DbusValue.UInt16(unsigned16);
                case 'i':
                    return DbusValue.Int32((int)ReadUInt32());
                case 'u':
                    return DbusValue.UInt32(ReadUInt32());
                case 'x':
                    Align(8);
                    Need(8);
                    long signed64 = little ? BinaryPrimitives.ReadInt64LittleEndian(data.AsSpan(Position)) : BinaryPrimitives.ReadInt64BigEndian(data.AsSpan(Position));
                    Position += 8;
                    return DbusValue.Int64(signed64);
                case 't':
                    Align(8);
                    Need(8);
                    ulong unsigned64 = little ? BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan(Position)) : BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(Position));
                    Position += 8;
                    return DbusValue.UInt64(unsigned64);
                case 'd':
                    Align(8);
                    Need(8);
                    double real = little ? BinaryPrimitives.ReadDoubleLittleEndian(data.AsSpan(Position)) : BinaryPrimitives.ReadDoubleBigEndian(data.AsSpan(Position));
                    Position += 8;
                    return DbusValue.Double(real);
                case 's':
                    Align(4);
                    return DbusValue.String(ReadText(true));
                case 'o':
                    Align(4);
                    return DbusValue.ObjectPath(ReadText(true));
                case 'g':
                    return DbusValue.TypeSignature(ReadText(false));
                case 'v':
                    string inner = ReadText(false);
                    return DbusValue.Variant(ReadValue(inner));
                case '(':
                case '{':
                    Align(8);
                    List<DbusValue> fields = [];
                    foreach (string member in signature.MemberTypes())
                    {
                        fields.Add(ReadValue(member));
                    }

                    return new DbusValue { Signature = signature, Items = fields };
                case 'a':
                    return ReadArray(signature);
                default:
                    throw new FormatException($"Cannot decode type '{signature}'");
            }
        }

        private DbusValue ReadArray(string signature)
        {
            string element = signature[1..];
            uint length = ReadUInt32();
            Align(element[0] switch { 'y' or 'g' or 'v' => 1, 'n' or 'q' => 2, 'b' or 'i' or 'u' or 's' or 'o' or 'a' => 4, _ => 8 });
            int end = Position + checked((int)length);
            Need((int)length);
            List<DbusValue> items = [];
            while (Position < end)
            {
                items.Add(ReadValue(element));
            }

            return new DbusValue { Signature = signature, Items = items };
        }
    }
}
