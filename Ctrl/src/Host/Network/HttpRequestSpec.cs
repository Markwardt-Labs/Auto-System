namespace Markwardt.ControlScript;

/// <summary>
/// One HTTP request as the fetcher sends it.
/// </summary>
internal sealed record HttpRequestSpec
{
    /// <summary>
    /// Gets the method name such as <c>GET</c>.
    /// </summary>
    public required string Method { get; init; }

    /// <summary>
    /// Gets the URL including its query.
    /// </summary>
    public required Uri Url { get; init; }

    /// <summary>
    /// Gets the request headers.
    /// </summary>
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Gets the body, or <see langword="null" />.
    /// </summary>
    public ReadOnlyMemory<byte>? Body { get; init; }

    /// <summary>
    /// Gets the content type of the body, or <see langword="null" />.
    /// </summary>
    public string? ContentType { get; init; }

    /// <summary>
    /// Gets the time allowed for the whole exchange including redirects, or <see langword="null" /> for no limit.
    /// </summary>
    public TimeSpan? Timeout { get; init; }

    /// <summary>
    /// Gets whether loopback, link-local and private addresses may be used.
    /// </summary>
    public bool AllowLocal { get; init; }

    /// <summary>
    /// Gets the most body bytes that are accepted.
    /// </summary>
    public long MaximumBytes { get; init; } = 64_000_000;
}
