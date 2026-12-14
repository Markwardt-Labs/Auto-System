namespace Markwardt.AutoSystem;

/// <summary>Tells why an agent could not do its work, from what its tool reported.</summary>
internal interface IFailureReasons
{
    /// <summary>Sorts a failure message.</summary>
    /// <param name="message">What the tool reported.</param>
    /// <returns><c>signin</c>, <c>limit</c> or <c>offline</c> when the user can do something about it, else null.</returns>
    string? Of(string? message);
}

/// <inheritdoc />
internal sealed class FailureReasons : IFailureReasons
{
    private readonly Regex signIn = new(@"\b401\b|\b403\b|authenticat|unauthori[sz]ed|not (logged|signed) in|log ?in again|sign ?in again|api key|oauth|credentials|token (has )?expired|expired token|please run /login", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private readonly Regex limit = new(@"\b429\b|\b529\b|rate.?limit|usage limit|limit reached|quota|overloaded|insufficient.{0,20}(credit|funds|balance)|credit balance", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private readonly Regex offline = new(@"ENOTFOUND|EAI_AGAIN|ECONNREFUSED|ECONNRESET|ETIMEDOUT|ENETUNREACH|getaddrinfo|could not resolve|network (is )?(unreachable|error)|connection (error|refused|reset|closed)|fetch failed|unable to connect|no internet|offline|name resolution", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <inheritdoc />
    public string? Of(string? message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return null;
        }

        return limit.IsMatch(message) ? "limit" : signIn.IsMatch(message) ? "signin" : offline.IsMatch(message) ? "offline" : null;
    }
}
