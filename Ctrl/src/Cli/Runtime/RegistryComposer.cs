namespace Markwardt.ControlScript;

/// <summary>
/// Builds registries of the built-ins that can be described without a running instance.
/// </summary>
internal interface IRegistryComposer
{
    /// <summary>
    /// Creates the registry the analyzer resolves names against: the core and host libraries.
    /// </summary>
    /// <param name="host">The host services whose libraries are registered.</param>
    /// <returns>The registry.</returns>
    IBuiltinRegistry Analysis(IHostServices host);

    /// <summary>
    /// Creates the registry <c>ctrl docs</c> describes: the analysis registry plus the interpreter, user interface, concurrency and <c>Runtime</c> libraries.
    /// </summary>
    /// <param name="host">The host services whose libraries are registered.</param>
    /// <returns>The registry.</returns>
    IBuiltinRegistry Documentation(IHostServices host);
}

/// <inheritdoc />
internal sealed class RegistryComposer : IRegistryComposer
{
    /// <inheritdoc />
    public IBuiltinRegistry Analysis(IHostServices host)
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        new CoreLibraries(new ValueOperations(registry), new SystemClock(), host.Output, host.PathContext).Register(registry);
        host.Libraries.Register(registry);
        new DesktopUiMembers().Register(registry);
        return registry;
    }

    /// <inheritdoc />
    public IBuiltinRegistry Documentation(IHostServices host)
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        new CoreLibraries(new ValueOperations(registry), new SystemClock(), host.Output, host.PathContext).Register(registry);
        new InterpreterLibrary().Register(registry);
        host.Libraries.Register(registry);
        new UiLibrary(new UiRuntimeAccessor()).Register(registry);
        new AutomationLibrary(new DisabledAutomationHost()).Register(registry);
        using RuntimeLibrary runtime = new(null!); // registering only declares the functions, so no run is needed to describe them
        runtime.Register(registry);
        InstanceScheduler scheduler = new();
        using ReactiveGraph graph = new(scheduler);
        new ConcurrencyLibrary(scheduler, graph, new TaskCombinators(scheduler, new SystemClock())).Register(registry);
        return registry;
    }
}
