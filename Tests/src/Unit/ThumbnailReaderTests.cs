namespace Markwardt.AutoSystem.Tests;

public sealed class ThumbnailReaderTests
{
    private static byte[] File(uint magic, uint seq, int width, int height, int stride, int payload)
    {
        byte[] data = new byte[32 + payload];
        BitConverter.GetBytes(magic).CopyTo(data, 0);
        BitConverter.GetBytes(1u).CopyTo(data, 4);
        BitConverter.GetBytes(seq).CopyTo(data, 8);
        BitConverter.GetBytes((uint)width).CopyTo(data, 12);
        BitConverter.GetBytes((uint)height).CopyTo(data, 16);
        BitConverter.GetBytes((uint)stride).CopyTo(data, 20);
        return data;
    }

    [Fact]
    public void ParsesAValidFile()
    {
        Thumbnail? thumbnail = new ThumbnailReader().Parse(File(0x4D485441, 7, 4, 2, 16, 32));
        Assert.NotNull(thumbnail);
        Assert.Equal(7u, thumbnail.Seq);
        Assert.Equal(4, thumbnail.Width);
        Assert.Equal(2, thumbnail.Height);
        Assert.Equal(32, thumbnail.Pixels.Length);
    }

    [Theory]
    [InlineData(0x12345678u, 4, 2, 16, 32)]
    [InlineData(0x4D485441u, 0, 2, 16, 32)]
    [InlineData(0x4D485441u, 4, 2, 8, 32)]
    [InlineData(0x4D485441u, 4, 2, 16, 31)]
    public void RejectsMalformedFiles(uint magic, int width, int height, int stride, int payload)
        => Assert.Null(new ThumbnailReader().Parse(File(magic, 1, width, height, stride, payload)));

    [Fact]
    public async Task MissingFileGivesNull()
        => Assert.Null(await new ThumbnailReader().Read("/does/not/exist.bgra"));
}
