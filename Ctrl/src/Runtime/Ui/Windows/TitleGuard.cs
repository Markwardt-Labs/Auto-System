namespace Markwardt.ControlScript;

/// <summary>
/// Keeps a script from titling a window or dialog <c>ctrl</c>, which would let it imitate the runtime's own approval window.
/// </summary>
internal interface ITitleGuard
{
    /// <summary>
    /// Returns a title a script may use.
    /// </summary>
    /// <param name="title">The title the script asked for, or <see langword="null" />.</param>
    /// <param name="fallback">What to show instead when the title is missing or is <c>ctrl</c>.</param>
    /// <returns>The title to show.</returns>
    string Safe(string? title, string fallback);
}

/// <inheritdoc />
internal sealed class TitleGuard : ITitleGuard
{
    /// <inheritdoc />
    public string Safe(string? title, string fallback)
        => string.IsNullOrWhiteSpace(title) || string.Equals(title.Trim(), "ctrl", StringComparison.OrdinalIgnoreCase) ? fallback : title;
}
