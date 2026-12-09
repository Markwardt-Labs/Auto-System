namespace Markwardt.ControlScript;

/// <summary>
/// The answer to an HTTP request.
/// </summary>
internal sealed record HttpResult
{
    /// <summary>
    /// Gets the status code.
    /// </summary>
    public required int Status { get; init; }

    /// <summary>
    /// Gets the headers with lowercase names; repeated headers are joined with a comma.
    /// </summary>
    public required IReadOnlyDictionary<string, string> Headers { get; init; }

    /// <summary>
    /// Gets the body, empty when it was streamed to a destination.
    /// </summary>
    public ReadOnlyMemory<byte> Body { get; init; }

    /// <summary>
    /// Gets whether the status is from 200 to 299.
    /// </summary>
    public bool Success => Status is >= 200 and <= 299;

    /// <summary>
    /// Decodes the body as text using the declared charset, UTF-8 by default.
    /// </summary>
    /// <returns>The text.</returns>
    public string Text()
    {
        Encoding encoding = Encoding.UTF8;
        if (Headers.TryGetValue("content-type", out string? type))
        {
            Match match = Regex.Match(type, @"charset\s*=\s*""?([\w\-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (match.Success)
            {
                try
                {
                    encoding = Encoding.GetEncoding(match.Groups[1].Value);
                }
                catch (ArgumentException)
                {
                    encoding = Encoding.UTF8;
                }
            }
        }

        return encoding.GetString(Body.Span);
    }
}
