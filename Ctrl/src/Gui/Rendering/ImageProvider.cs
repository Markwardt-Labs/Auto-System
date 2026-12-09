namespace Markwardt.ControlScript;

/// <summary>
/// Loads and caches images by path, for layout (natural sizes) and rendering.
/// </summary>
internal interface IImageProvider
{
    /// <summary>
    /// Gets the natural size of an image in pixels.
    /// </summary>
    /// <param name="path">The image path; relative paths resolve against the current directory.</param>
    /// <returns>The size, or null when the image cannot be read.</returns>
    SceneSize? GetSize(string path);

    /// <summary>
    /// Loads an image.
    /// </summary>
    /// <param name="path">The image path.</param>
    /// <returns>The decoded image, or null when it cannot be read.</returns>
    SKImage? Load(string path);
}

/// <inheritdoc />
internal sealed class ImageProvider : IImageProvider
{
    private readonly Lock gate = new();

    private readonly Dictionary<string, SKImage?> images = [];

    /// <inheritdoc />
    public SceneSize? GetSize(string path)
    {
        SKImage? image = Load(path);
        return image is null ? null : new SceneSize(image.Width, image.Height);
    }

    /// <inheritdoc />
    public SKImage? Load(string path)
    {
        lock (gate)
        {
            if (!images.TryGetValue(path, out SKImage? image))
            {
                try
                {
                    image = File.Exists(path) ? SKImage.FromEncodedData(path) : null;
                }
                catch (IOException)
                {
                    image = null;
                }

                images[path] = image;
            }

            return image;
        }
    }
}
