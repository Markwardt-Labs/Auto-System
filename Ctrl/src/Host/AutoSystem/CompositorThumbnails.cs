namespace Markwardt.ControlScript;

/// <summary>
/// Turns the compositor's raw window thumbnails into PNG files that an <c>Image</c> can show.
/// </summary>
internal interface ICompositorThumbnails
{
    /// <summary>
    /// Converts a thumbnail file to a PNG, reusing the PNG of the same window and sequence number when it exists.
    /// </summary>
    /// <param name="window">The window identifier.</param>
    /// <param name="sequence">The thumbnail sequence number.</param>
    /// <param name="source">The path of the compositor's <c>.bgra</c> file.</param>
    /// <param name="cancellation">Cancels the conversion.</param>
    /// <returns>The path of the PNG.</returns>
    /// <exception cref="ScriptException">An <c>InputOutputError</c> when the file is missing or malformed.</exception>
    ValueTask<string> Convert(long window, long sequence, string source, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="environment">The runtime's environment variables.</param>
internal sealed class CompositorThumbnails(IReadOnlyDictionary<string, string> environment) : ICompositorThumbnails
{
    private readonly int headerLength = 32;

    private string Folder()
    {
        string cache = environment.GetValueOrDefault("XDG_CACHE_HOME") is { Length: > 0 } configured ? configured : Path.Combine(environment.GetValueOrDefault("HOME") ?? "/tmp", ".cache");
        string folder = Path.Combine(cache, "ctrl", "thumbnails");
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <inheritdoc />
    public async ValueTask<string> Convert(long window, long sequence, string source, CancellationToken cancellation = default)
    {
        string folder = Folder();
        string target = Path.Combine(folder, $"{window}-{sequence}.png");
        if (File.Exists(target))
        {
            return target;
        }

        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(source, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw ScriptException.InputOutputError($"Cannot read the thumbnail {source}: {exception.Message}");
        }

        if (bytes.Length < headerLength)
        {
            throw ScriptException.InputOutputError($"The thumbnail {source} is too short");
        }

        int width = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12, 4));
        int height = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(16, 4));
        int stride = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(20, 4));
        if (width <= 0 || height <= 0 || stride < width * 4 || bytes.Length < headerLength + (long)stride * height)
        {
            throw ScriptException.InputOutputError($"The thumbnail {source} is malformed");
        }

        SKImageInfo info = new(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using SKBitmap bitmap = new(info);
        for (int row = 0; row < height; row++)
        {
            Marshal.Copy(bytes, headerLength + row * stride, bitmap.GetPixels() + row * bitmap.RowBytes, width * 4);
        }

        string temporary = Path.Combine(folder, $".{Guid.NewGuid():N}.png");
        using (SKImage image = SKImage.FromBitmap(bitmap))
        using (SKData data = image.Encode(SKEncodedImageFormat.Png, 100))
        await using (FileStream stream = File.Create(temporary))
        {
            data.SaveTo(stream);
        }

        File.Move(temporary, target, true);
        foreach (string old in Directory.EnumerateFiles(folder, $"{window}-*.png").Where(path => path != target))
        {
            File.Delete(old);
        }

        return target;
    }
}
