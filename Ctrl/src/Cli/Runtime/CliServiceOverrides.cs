namespace Markwardt.ControlScript;

/// <summary>
/// Replacements for the shared command services, so that tests can substitute the runtime connection, the tooling or the store.
/// </summary>
internal sealed record CliServiceOverrides
{
    /// <summary>
    /// Gets a replacement for the runtime locations.
    /// </summary>
    public IRuntimeLocations? Locations { get; init; }

    /// <summary>
    /// Gets a replacement for the runtime folders used by the local store.
    /// </summary>
    public IRuntimeFolders? Folders { get; init; }

    /// <summary>
    /// Gets a replacement for the runtime connector.
    /// </summary>
    public IRuntimeConnector? Connector { get; init; }

    /// <summary>
    /// Gets a replacement for the language tooling.
    /// </summary>
    public IToolingServices? Tooling { get; init; }

    /// <summary>
    /// Gets a replacement for the documentation generator.
    /// </summary>
    public IDocsGenerator? Docs { get; init; }

    /// <summary>
    /// Gets a replacement for the guide reader.
    /// </summary>
    public IGuideText? Guide { get; init; }

    /// <summary>
    /// Gets a replacement for the builder of in-process runtimes.
    /// </summary>
    public IRuntimeHostFactory? Hosts { get; init; }

    /// <summary>
    /// Gets a replacement for the local store admin.
    /// </summary>
    public IStoreAdmin? Store { get; init; }
}
