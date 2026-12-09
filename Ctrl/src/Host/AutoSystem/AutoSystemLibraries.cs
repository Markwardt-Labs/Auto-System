namespace Markwardt.ControlScript;

/// <summary>
/// Registers the namespaces that expose the Auto System core library to scripts. Each library takes the lazily built <see cref="IAutoSystemServices"/>, so the core object graph exists only when a script uses one of them.
/// </summary>
/// <param name="accessor">Finds the calling instance.</param>
/// <param name="services">The core services, built on first use.</param>
internal sealed class AutoSystemLibraries(IInstanceContextAccessor accessor, Lazy<IAutoSystemServices> services) : IBuiltinLibrary
{
    /// <summary>
    /// Gets the finder of the calling instance for the libraries.
    /// </summary>
    public IInstanceContextAccessor Accessor { get; } = accessor;

    /// <summary>
    /// Gets the lazily built core services.
    /// </summary>
    public Lazy<IAutoSystemServices> Services { get; } = services;

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        new AgentsLibrary(Accessor, Services).Register(registry);
    }
}
