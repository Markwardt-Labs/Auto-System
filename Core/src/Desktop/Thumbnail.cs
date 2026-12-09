namespace Markwardt.AutoSystem;

/// <summary>A window thumbnail: premultiplied BGRA pixels.</summary>
/// <param name="Seq">The sequence number of the thumbnail.</param>
/// <param name="Width">The width in pixels.</param>
/// <param name="Height">The height in pixels.</param>
/// <param name="Stride">The bytes per row.</param>
/// <param name="Pixels">The pixel data.</param>
public sealed record Thumbnail(uint Seq, int Width, int Height, int Stride, ReadOnlyMemory<byte> Pixels);
