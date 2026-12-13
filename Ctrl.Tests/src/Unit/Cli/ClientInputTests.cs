namespace Markwardt.ControlScript.Tests;

public sealed class ClientInputTests
{
    private ClientInput Create(Stream? bytes, string text = "")
        => new(new CommandStreams { Output = new StringWriter(), Error = new StringWriter(), Input = new StringReader(text), InputBytes = bytes });

    private Stream Pieces(params byte[][] pieces)
        => new OneReadStream(new(pieces));

    [Fact]
    public void ATerminalIsReadByTheLine()
    {
        ClientInput input = Create(null, "one\ntwo");

        Assert.Equal(("one\n", false), input.Read());
        Assert.Equal(("two\n", false), input.Read());
        Assert.Equal((string.Empty, true), input.Read());
    }

    [Fact]
    public void APipeGivesWhatIsThereAndKeepsTheTextAsItIs()
    {
        ClientInput input = Create(Pieces("a\r\nb"u8.ToArray(), "c"u8.ToArray()));

        Assert.Equal(("a\r\nb", false), input.Read());
        Assert.Equal(("c", false), input.Read());
        Assert.Equal((string.Empty, true), input.Read());
    }

    [Fact]
    public void ACharacterSplitBetweenTwoPiecesIsPutTogether()
    {
        byte[] bytes = Encoding.UTF8.GetBytes("é");
        ClientInput input = Create(Pieces([bytes[0]], [bytes[1]]));

        Assert.Equal((string.Empty, false), input.Read());
        Assert.Equal(("é", false), input.Read());
    }

    [Fact]
    public void ACharacterCutOffByTheEndIsReplaced()
    {
        ClientInput input = Create(Pieces([Encoding.UTF8.GetBytes("é")[0]]));

        input.Read();

        Assert.Equal(("�", true), input.Read());
    }

    private sealed class OneReadStream(Queue<byte[]> pieces) : MemoryStream
    {
        public override int Read(Span<byte> buffer)
        {
            if (!pieces.TryDequeue(out byte[]? piece))
            {
                return 0;
            }

            piece.CopyTo(buffer);
            return piece.Length;
        }
    }
}
