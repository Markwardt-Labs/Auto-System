namespace Markwardt.ControlScript.Tests;

public sealed class DbusCodecTests
{
    private readonly DbusCodec codec = new();

    private DbusMessage RoundTrip(DbusMessage message)
        => codec.Decode(codec.Encode(message).Span);

    public static TheoryData<string> Names()
        => new()
        {
            "byte",
            "bool true",
            "bool false",
            "int16",
            "uint16",
            "int32",
            "uint32",
            "int64",
            "uint64",
            "double",
            "string",
            "empty string",
            "path",
            "signature",
            "variant string",
            "variant nested",
            "empty byte array",
            "byte array",
            "int array",
            "empty int64 array",
            "int64 array",
            "double array",
            "string array",
            "array of arrays",
            "struct",
            "array of structs",
            "dictionary",
            "empty dictionary",
            "dictionary of arrays",
            "dictionary with int64 values",
            "struct with array",
        };

    private DbusValue Make(string name)
        => name switch
        {
            "byte" => DbusValue.Byte(200),
            "bool true" => DbusValue.Boolean(true),
            "bool false" => DbusValue.Boolean(false),
            "int16" => DbusValue.Int16(-1234),
            "uint16" => DbusValue.UInt16(65000),
            "int32" => DbusValue.Int32(-2000000000),
            "uint32" => DbusValue.UInt32(4000000000),
            "int64" => DbusValue.Int64(-9000000000000000000),
            "uint64" => DbusValue.UInt64(18000000000000000000),
            "double" => DbusValue.Double(3.25),
            "string" => DbusValue.String("héllo wörld ✓"),
            "empty string" => DbusValue.String(string.Empty),
            "path" => DbusValue.ObjectPath("/org/freedesktop/DBus"),
            "signature" => DbusValue.TypeSignature("a{sv}"),
            "variant string" => DbusValue.Variant(DbusValue.String("x")),
            "variant nested" => DbusValue.Variant(DbusValue.Variant(DbusValue.Int32(5))),
            "empty byte array" => DbusValue.Array("y", []),
            "byte array" => DbusValue.Array("y", [DbusValue.Byte(1), DbusValue.Byte(2), DbusValue.Byte(3)]),
            "int array" => DbusValue.Array("i", [DbusValue.Int32(1), DbusValue.Int32(-2)]),
            "empty int64 array" => DbusValue.Array("x", []),
            "int64 array" => DbusValue.Array("x", [DbusValue.Int64(1), DbusValue.Int64(2)]),
            "double array" => DbusValue.Array("d", [DbusValue.Double(1.5)]),
            "string array" => DbusValue.Array("s", [DbusValue.String("a"), DbusValue.String("bb")]),
            "array of arrays" => DbusValue.Array("as", [DbusValue.Array("s", [DbusValue.String("a")]), DbusValue.Array("s", [])]),
            "struct" => DbusValue.Struct([DbusValue.Byte(1), DbusValue.Int64(2), DbusValue.String("three")]),
            "array of structs" => DbusValue.Array("(is)", [DbusValue.Struct([DbusValue.Int32(1), DbusValue.String("a")]), DbusValue.Struct([DbusValue.Int32(2), DbusValue.String("b")])]),
            "dictionary" => DbusValue.Dictionary([new("a", DbusValue.Int32(1)), new("b", DbusValue.String("two"))]),
            "empty dictionary" => DbusValue.Dictionary([]),
            "dictionary of arrays" => DbusValue.Array("{sas}", [DbusValue.Entry(DbusValue.String("k"), DbusValue.Array("s", [DbusValue.String("v")]))]),
            "dictionary with int64 values" => DbusValue.Array("{sx}", [DbusValue.Entry(DbusValue.String("k"), DbusValue.Int64(7))]),
            "struct with array" => DbusValue.Struct([DbusValue.Array("y", [DbusValue.Byte(9)]), DbusValue.Double(2)]),
            _ => throw new ArgumentException(name),
        };

    [Theory]
    [MemberData(nameof(Names))]
    public void EveryValueSurvivesARoundTrip(string name)
    {
        DbusValue value = Make(name);
        DbusMessage decoded = RoundTrip(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 4, Path = "/a", Interface = "a.B", Member = "C", Destination = "a.b", Body = [value] });
        Assert.Single(decoded.Body);
        DbusAssert.Same(value, decoded.Body[0]);
    }

    [Theory]
    [MemberData(nameof(Names))]
    public void ValuesAfterAPrefixStayAlignedRelativeToTheBody(string name)
    {
        DbusValue value = Make(name);
        DbusMessage decoded = RoundTrip(new DbusMessage { Kind = DbusMessageKind.MethodReturn, Serial = 2, ReplySerial = 1, Body = [DbusValue.Byte(1), value, DbusValue.Byte(2)] });
        Assert.Equal(3, decoded.Body.Count);
        DbusAssert.Same(value, decoded.Body[1]);
        Assert.Equal((byte)2, decoded.Body[2].Scalar);
    }

    [Fact]
    public void HeaderFieldsRoundTrip()
    {
        DbusMessage original = new() { Kind = DbusMessageKind.Signal, Serial = 99, Flags = 1, Path = "/p", Interface = "i.f", Member = "M", Sender = ":1.7", Destination = "d.e", Body = [DbusValue.String("a")] };
        DbusMessage decoded = RoundTrip(original);
        Assert.Equal(DbusMessageKind.Signal, decoded.Kind);
        Assert.Equal(99u, decoded.Serial);
        Assert.Equal((byte)1, decoded.Flags);
        Assert.Equal("/p", decoded.Path);
        Assert.Equal("i.f", decoded.Interface);
        Assert.Equal("M", decoded.Member);
        Assert.Equal(":1.7", decoded.Sender);
        Assert.Equal("d.e", decoded.Destination);
        Assert.Equal("s", decoded.Signature);
    }

    [Fact]
    public void ErrorRepliesCarryTheErrorNameAndReplySerial()
    {
        DbusMessage decoded = RoundTrip(new DbusMessage { Kind = DbusMessageKind.Error, Serial = 3, ReplySerial = 12, ErrorName = "org.example.Failed", Body = [DbusValue.String("nope")] });
        Assert.Equal("org.example.Failed", decoded.ErrorName);
        Assert.Equal(12u, decoded.ReplySerial);
    }

    [Fact]
    public void AMessageWithoutABodyHasNoSignatureField()
    {
        DbusMessage decoded = RoundTrip(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 1, Path = "/", Member = "Hello", Interface = "a.b", Destination = "x.y" });
        Assert.Empty(decoded.Body);
        Assert.Equal(string.Empty, decoded.Signature);
    }

    [Fact]
    public void EncodingStartsWithTheLittleEndianHeader()
    {
        ReadOnlySpan<byte> bytes = codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 5, Path = "/", Member = "M", Body = [DbusValue.UInt32(1)] }).Span;
        Assert.Equal((byte)'l', bytes[0]);
        Assert.Equal((byte)1, bytes[1]);
        Assert.Equal((byte)1, bytes[3]);
        Assert.Equal(4u, BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]));
        Assert.Equal(5u, BinaryPrimitives.ReadUInt32LittleEndian(bytes[8..]));
    }

    [Fact]
    public void TheBodyStartsOnAnEightByteBoundary()
    {
        ReadOnlySpan<byte> bytes = codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 5, Path = "/a", Member = "Member", Body = [DbusValue.Int64(1)] }).Span;
        uint fields = BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]);
        int bodyStart = (16 + (int)fields + 7) / 8 * 8;
        Assert.Equal(bytes.Length - 8, bodyStart);
    }

    [Fact]
    public void MessageLengthMatchesTheEncodedLength()
    {
        ReadOnlyMemory<byte> bytes = codec.Encode(new DbusMessage { Kind = DbusMessageKind.Signal, Serial = 1, Path = "/x", Interface = "a.b", Member = "S", Body = [DbusValue.String("payload"), DbusValue.Array("i", [DbusValue.Int32(1)])] });
        Assert.Equal(bytes.Length, codec.MessageLength(bytes.Span[..16]));
    }

    [Fact]
    public void ABigEndianMessageDecodes()
    {
        byte[] bytes =
        [
            (byte)'B', 2, 0, 1,
            0, 0, 0, 4,
            0, 0, 0, 7,
            0, 0, 0, 15,
            5, 1, (byte)'u', 0, 0, 0, 0, 3,
            8, 1, (byte)'g', 0, 1, (byte)'u', 0,
            0,
            0, 0, 0, 42,
        ];
        Assert.Equal(36, codec.MessageLength(bytes.AsSpan(0, 16)));
        DbusMessage decoded = codec.Decode(bytes);
        Assert.Equal(DbusMessageKind.MethodReturn, decoded.Kind);
        Assert.Equal(7u, decoded.Serial);
        Assert.Equal(3u, decoded.ReplySerial);
        Assert.Equal(42u, decoded.Body[0].Scalar);
    }

    [Fact]
    public void ALongStringLengthPrefixInBigEndianDecodes()
    {
        byte[] bytes =
        [
            (byte)'B', 2, 0, 1,
            0, 0, 0, 8,
            0, 0, 0, 1,
            0, 0, 0, 15,
            5, 1, (byte)'u', 0, 0, 0, 0, 1,
            8, 1, (byte)'g', 0, 1, (byte)'s', 0,
            0,
            0, 0, 0, 3, (byte)'a', (byte)'b', (byte)'c', 0,
        ];
        Assert.Equal("abc", codec.Decode(bytes).Body[0].Scalar);
    }

    [Fact]
    public void ABadEndianMarkerIsRejected()
        => Assert.Throws<FormatException>(() => codec.MessageLength(new byte[16]));

    [Fact]
    public void ABadProtocolVersionIsRejected()
    {
        byte[] bytes = codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 1, Path = "/", Member = "M" }).ToArray();
        bytes[3] = 2;
        Assert.Throws<FormatException>(() => codec.MessageLength(bytes.AsSpan(0, 16)));
    }

    [Fact]
    public void AShortPrefixIsRejected()
        => Assert.Throws<FormatException>(() => codec.MessageLength(new byte[8]));

    [Fact]
    public void AnOversizedBodyLengthIsRejected()
    {
        byte[] bytes = new byte[16];
        bytes[0] = (byte)'l';
        bytes[3] = 1;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 0xFFFFFFF0);
        Assert.Throws<FormatException>(() => codec.MessageLength(bytes));
    }

    [Fact]
    public void ATruncatedMessageIsRejected()
    {
        byte[] bytes = codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 1, Path = "/", Member = "M", Body = [DbusValue.String("hello")] }).ToArray();
        Assert.Throws<FormatException>(() => codec.Decode(bytes.AsSpan(0, bytes.Length - 2)));
    }

    [Fact]
    public void AnArrayLongerThanTheBodyIsRejected()
    {
        byte[] bytes = codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodReturn, Serial = 1, ReplySerial = 1, Body = [DbusValue.Array("y", [DbusValue.Byte(1)])] }).ToArray();
        bytes[^5] = 0xFF;
        Assert.ThrowsAny<Exception>(() => codec.Decode(bytes));
    }

    [Fact]
    public void AnUnencodableTypeIsRejected()
        => Assert.Throws<FormatException>(() => codec.Encode(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 1, Path = "/", Member = "M", Body = [new DbusValue { Signature = "h", Scalar = 1 }] }));

    [Fact]
    public void ALargeArrayRoundTrips()
    {
        DbusValue array = DbusValue.Array("u", Enumerable.Range(0, 5000).Select(index => DbusValue.UInt32((uint)index)));
        DbusMessage decoded = RoundTrip(new DbusMessage { Kind = DbusMessageKind.MethodReturn, Serial = 1, ReplySerial = 1, Body = [array] });
        Assert.Equal(5000, decoded.Body[0].Items.Count);
        Assert.Equal(4999u, decoded.Body[0].Items[4999].Scalar);
    }

    [Fact]
    public void SeveralBodyValuesKeepTheirOrder()
    {
        DbusMessage decoded = RoundTrip(new DbusMessage { Kind = DbusMessageKind.MethodCall, Serial = 1, Path = "/", Member = "M", Body = [DbusValue.String("a"), DbusValue.Int32(2), DbusValue.Boolean(true)] });
        Assert.Equal("sib", decoded.Signature);
        Assert.Equal("a", decoded.Body[0].Scalar);
        Assert.Equal(2, decoded.Body[1].Scalar);
        Assert.Equal(true, decoded.Body[2].Scalar);
    }
}
