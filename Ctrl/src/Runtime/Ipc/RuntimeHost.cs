namespace Markwardt.ControlScript;

/// <summary>
/// A composed runtime: the host services, the instance manager and everything the protocol and the foreground command need around it.
/// </summary>
internal interface IRuntimeHost : IAsyncDisposable
{
    /// <summary>
    /// Gets the instance manager.
    /// </summary>
    IInstanceManager Manager { get; }

    /// <summary>
    /// Gets the host services, which own the machine data store and the log sink.
    /// </summary>
    IHostServices Host { get; }

    /// <summary>
    /// Gets the registry of built-ins.
    /// </summary>
    IBuiltinRegistry Registry { get; }

    /// <summary>
    /// Gets the language tooling.
    /// </summary>
    IToolingServices Tooling { get; }

    /// <summary>
    /// Gets the gateway from the protocol to the instance manager.
    /// </summary>
    IInstanceGateway Gateway { get; }

    /// <summary>
    /// Gets the admin of the machine data store.
    /// </summary>
    IStoreAdmin Store { get; }

    /// <summary>
    /// Gets the encoder of protocol JSON.
    /// </summary>
    IIpcEncoder Encoder { get; }
}

/// <inheritdoc />
internal sealed class RuntimeHost(IInstanceManager manager, IHostServices host, IBuiltinRegistry registry, IToolingServices tooling, IInstanceGateway gateway, IStoreAdmin store, IIpcEncoder encoder) : IRuntimeHost
{
    /// <inheritdoc />
    public IInstanceManager Manager { get; } = manager;

    /// <inheritdoc />
    public IHostServices Host { get; } = host;

    /// <inheritdoc />
    public IBuiltinRegistry Registry { get; } = registry;

    /// <inheritdoc />
    public IToolingServices Tooling { get; } = tooling;

    /// <inheritdoc />
    public IInstanceGateway Gateway { get; } = gateway;

    /// <inheritdoc />
    public IStoreAdmin Store { get; } = store;

    /// <inheritdoc />
    public IIpcEncoder Encoder { get; } = encoder;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await Manager.StopAll();
        await Manager.DisposeAsync();
        await Host.Store.DisposeAsync();
    }
}
