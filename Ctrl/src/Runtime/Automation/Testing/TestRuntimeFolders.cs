namespace Markwardt.ControlScript;

/// <summary>
/// The runtime folders of one test: everything lives under one throwaway folder, so a test has its own saved states, data store and log and never touches the user's.
/// </summary>
/// <param name="root">The throwaway folder.</param>
internal sealed class TestRuntimeFolders(string root) : IRuntimeFolders
{
    /// <inheritdoc />
    public string HomeDirectory { get; } = Path.Combine(root, "home");

    /// <inheritdoc />
    public string ConfigurationHome { get; } = Path.Combine(root, "config");

    /// <inheritdoc />
    public string DataHome { get; } = Path.Combine(root, "data");

    /// <inheritdoc />
    public string CacheHome { get; } = Path.Combine(root, "cache");

    /// <inheritdoc />
    public string StateHome { get; } = Path.Combine(root, "state");
}
