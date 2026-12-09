namespace Markwardt.ControlScript.Tests;

public sealed class IpcLineReaderTests
{
    private IpcLineReader Reader(string text, int maximum = 100)
        => new(new MemoryStream(Encoding.UTF8.GetBytes(text)), maximum);

    private async Task<string?> Next(IpcLineReader reader)
    {
        ReadOnlyMemory<byte>? line = await reader.Read();
        return line is null ? null : Encoding.UTF8.GetString(line.Value.Span);
    }

    [Fact]
    public async Task ReadsLines()
    {
        IpcLineReader reader = Reader("one\ntwo\n");

        Assert.Equal("one", await Next(reader));
        Assert.Equal("two", await Next(reader));
        Assert.Null(await Next(reader));
    }

    [Fact]
    public async Task EmptyStreamEndsImmediately()
        => Assert.Null(await Next(Reader(string.Empty)));

    [Fact]
    public async Task EmptyLinesAreReturnedEmpty()
    {
        IpcLineReader reader = Reader("\n\nx\n");

        Assert.Equal(string.Empty, await Next(reader));
        Assert.Equal(string.Empty, await Next(reader));
        Assert.Equal("x", await Next(reader));
    }

    [Fact]
    public async Task UnterminatedTailIsDropped()
    {
        IpcLineReader reader = Reader("one\ntail");

        Assert.Equal("one", await Next(reader));
        Assert.Null(await Next(reader));
    }

    [Fact]
    public async Task LineExactlyAtTheLimitIsAccepted()
    {
        IpcLineReader reader = Reader(new string('a', 10) + "\n", 10);

        Assert.Equal(new string('a', 10), await Next(reader));
    }

    [Fact]
    public async Task LineOverTheLimitIsRejected()
    {
        IpcLineReader reader = Reader(new string('a', 11) + "\n", 10);

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await reader.Read());

        Assert.Equal(IpcErrorCode.InvalidRequest, failure.Code);
        Assert.Contains("longer than 10", failure.Message);
    }

    [Fact]
    public async Task LongUnterminatedInputIsRejectedWithoutReadingAll()
    {
        IpcLineReader reader = Reader(new string('a', 50_000), 100);

        await Assert.ThrowsAsync<IpcException>(async () => await reader.Read());
    }

    [Fact]
    public async Task LinesLongerThanTheBufferAreAssembled()
    {
        string text = new('b', 40_000);
        IpcLineReader reader = Reader(text + "\nnext\n", 100_000);

        Assert.Equal(text, await Next(reader));
        Assert.Equal("next", await Next(reader));
    }

    [Fact]
    public async Task MultibyteCharactersSurvive()
    {
        IpcLineReader reader = Reader("héllo wörld\n");

        Assert.Equal("héllo wörld", await Next(reader));
    }
}
