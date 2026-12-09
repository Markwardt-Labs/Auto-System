namespace Markwardt.AutoSystem;

/// <summary>Reads thumbnail files written by the compositor.</summary>
public interface IThumbnailReader
{
    /// <summary>Reads a thumbnail file, or returns null when it is missing or malformed.</summary>
    /// <param name="path">The file the compositor wrote.</param>
    /// <param name="cancellation">Cancels the read.</param>
    Task<Thumbnail?> Read(string path, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class ThumbnailReader : IThumbnailReader
{
    private readonly uint magicNumber = 0x4D485441;
    private readonly int headerSize = 32;

    /// <inheritdoc />
    public async Task<Thumbnail?> Read(string path, CancellationToken cancellation = default)
    {
        byte[] data;
        try
        {
            data = await File.ReadAllBytesAsync(path, cancellation);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        return Parse(data);
    }

    internal Thumbnail? Parse(ReadOnlyMemory<byte> data)
    {
        if (data.Length < headerSize)
        {
            return null;
        }

        ReadOnlySpan<byte> header = data.Span;
        uint magic = BitConverter.ToUInt32(header[..4]);
        uint seq = BitConverter.ToUInt32(header[8..12]);
        int width = (int)BitConverter.ToUInt32(header[12..16]);
        int height = (int)BitConverter.ToUInt32(header[16..20]);
        int stride = (int)BitConverter.ToUInt32(header[20..24]);
        if (magic != magicNumber || width <= 0 || height <= 0 || stride < width * 4 || data.Length < headerSize + (long)stride * height)
        {
            return null;
        }

        return new Thumbnail(seq, width, height, stride, data[headerSize..(headerSize + (stride * height))]);
    }
}
