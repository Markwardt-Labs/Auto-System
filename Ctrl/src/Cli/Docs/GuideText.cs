namespace Markwardt.ControlScript;

/// <summary>
/// Provides the one-page guide that <c>ctrl docs --guide</c> prints.
/// </summary>
internal interface IGuideText
{
    /// <summary>
    /// Reads the guide: the copy embedded in the executable, or a <c>Docs/Guide.md</c> next to it or in a parent folder.
    /// </summary>
    /// <param name="cancellation">A token cancelling the read.</param>
    /// <returns>The guide text, or null when it cannot be found.</returns>
    ValueTask<string?> Read(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class GuideText : IGuideText
{
    private readonly string resourceName = "Guide.md";

    /// <inheritdoc />
    public async ValueTask<string?> Read(CancellationToken cancellation = default)
    {
        await using Stream? embedded = typeof(GuideText).Assembly.GetManifestResourceStream(resourceName);
        if (embedded is not null)
        {
            using StreamReader reader = new(embedded, Encoding.UTF8);
            return await reader.ReadToEndAsync(cancellation);
        }

        for (string? directory = AppContext.BaseDirectory; directory is not null; directory = Path.GetDirectoryName(directory))
        {
            string candidate = Path.Combine(directory, "Docs", "Guide.md");
            if (File.Exists(candidate))
            {
                return await File.ReadAllTextAsync(candidate, cancellation);
            }
        }

        return null;
    }
}
