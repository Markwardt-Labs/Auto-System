namespace Markwardt.ControlScript.Tests;

public sealed class CompositorThumbnailsTests : IDisposable
{
    private readonly TemporaryFolder folder = new();
    private readonly CompositorThumbnails thumbnails;

    public CompositorThumbnailsTests()
        => thumbnails = new CompositorThumbnails(new Dictionary<string, string> { ["XDG_CACHE_HOME"] = folder.Combine("cache") });

    public void Dispose()
        => folder.Dispose();

    private string Raw(string name, int width, int height, int stride, uint sequence, byte blue, byte green, byte red)
    {
        byte[] bytes = new byte[32 + stride * height];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0, 4), 0x42474154);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8, 4), sequence);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12, 4), (uint)width);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(16, 4), (uint)height);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(20, 4), (uint)stride);
        for (int row = 0; row < height; row++)
        {
            for (int column = 0; column < width; column++)
            {
                int offset = 32 + row * stride + column * 4;
                bytes[offset] = blue;
                bytes[offset + 1] = green;
                bytes[offset + 2] = red;
                bytes[offset + 3] = 255;
            }
        }

        string path = folder.Combine(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public async Task ARawThumbnailBecomesAPngNamedByWindowAndSequence()
    {
        string source = Raw("5.bgra", 3, 2, 16, 4, 10, 20, 200);

        string path = await thumbnails.Convert(5, 4, source);

        Assert.EndsWith("5-4.png", path, StringComparison.Ordinal);
        using SKBitmap bitmap = SKBitmap.Decode(path);
        Assert.Equal((3, 2), (bitmap.Width, bitmap.Height));
        Assert.Equal(new SKColor(200, 20, 10), bitmap.GetPixel(1, 1));
    }

    [Fact]
    public async Task ANewSequenceReplacesTheOlderPngOfTheSameWindow()
    {
        string first = await thumbnails.Convert(5, 1, Raw("a.bgra", 2, 2, 8, 1, 0, 0, 0));
        string second = await thumbnails.Convert(5, 2, Raw("b.bgra", 2, 2, 8, 2, 0, 0, 0));
        string other = await thumbnails.Convert(6, 1, Raw("c.bgra", 2, 2, 8, 1, 0, 0, 0));

        Assert.False(File.Exists(first));
        Assert.True(File.Exists(second));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public async Task ASequenceThatWasConvertedIsReused()
    {
        string source = Raw("a.bgra", 2, 2, 8, 1, 0, 0, 0);
        string first = await thumbnails.Convert(5, 1, source);
        File.Delete(source);

        Assert.Equal(first, await thumbnails.Convert(5, 1, source));
    }

    [Fact]
    public async Task AMissingFileIsAnInputOutputError()
        => Assert.Equal("InputOutputError", (await Assert.ThrowsAsync<ScriptException>(async () => await thumbnails.Convert(1, 1, folder.Combine("none.bgra")))).Error.Kind.Name);

    [Fact]
    public async Task AShortOrInconsistentFileIsAnInputOutputError()
    {
        string shortFile = folder.Write("short.bgra", "tiny");
        string lie = Raw("lie.bgra", 100, 100, 400, 1, 0, 0, 0);
        File.WriteAllBytes(lie, File.ReadAllBytes(lie)[..64]);

        Assert.Equal("InputOutputError", (await Assert.ThrowsAsync<ScriptException>(async () => await thumbnails.Convert(1, 1, shortFile))).Error.Kind.Name);
        Assert.Equal("InputOutputError", (await Assert.ThrowsAsync<ScriptException>(async () => await thumbnails.Convert(2, 1, lie))).Error.Kind.Name);
    }
}
