namespace Markwardt.ControlScript;

/// <summary>
/// The rules for which environment variables the runtime and its children inherit and which are hidden from listings.
/// </summary>
internal interface IEnvironmentFilter
{
    /// <summary>
    /// Tells whether a name looks like it holds a secret (it contains <c>TOKEN</c>, <c>SECRET</c>, <c>KEY</c> or <c>PASSWORD</c>).
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>Whether it looks secret.</returns>
    bool IsSecret(string name);

    /// <summary>
    /// Reduces a full environment to what a runtime or child process inherits: <c>HOME</c>, <c>PATH</c>, <c>LANG</c>, <c>XDG_*</c>, <c>AUTOSYS_*</c>, <c>DISPLAY</c>, <c>WAYLAND_DISPLAY</c> and <c>DBUS_SESSION_BUS_ADDRESS</c>, without secret-looking names.
    /// </summary>
    /// <param name="source">The full environment.</param>
    /// <returns>The reduced environment.</returns>
    IReadOnlyDictionary<string, string> Reduce(IReadOnlyDictionary<string, string> source);
}

/// <summary>
/// The default environment filter.
/// </summary>
internal sealed class EnvironmentFilter : IEnvironmentFilter
{
    private readonly string[] secretWords = ["TOKEN", "SECRET", "KEY", "PASSWORD"];
    private readonly string[] inheritedNames = ["HOME", "PATH", "LANG", "DISPLAY", "WAYLAND_DISPLAY", "DBUS_SESSION_BUS_ADDRESS"];

    /// <inheritdoc />
    public bool IsSecret(string name)
        => secretWords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Reduce(IReadOnlyDictionary<string, string> source)
        => source.Where(pair => (inheritedNames.Contains(pair.Key, StringComparer.Ordinal) || pair.Key.StartsWith("XDG_", StringComparison.Ordinal) || pair.Key.StartsWith("AUTOSYS_", StringComparison.Ordinal)) && !IsSecret(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
}
