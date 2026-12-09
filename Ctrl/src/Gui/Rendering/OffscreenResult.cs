namespace Markwardt.ControlScript;

/// <summary>
/// A rendered bitmap and where the content sits in it.
/// </summary>
/// <param name="Bitmap">The bitmap, owned by the caller.</param>
/// <param name="ContentInsets">The distance from each bitmap edge to the content, in layout pixels: the shadow extent of a window rendered with effects, else zero.</param>
internal sealed record OffscreenResult(SKBitmap Bitmap, SceneInsets ContentInsets) : IDisposable
{
    /// <inheritdoc />
    public void Dispose()
        => Bitmap.Dispose();
}
