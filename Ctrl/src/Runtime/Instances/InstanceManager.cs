namespace Markwardt.ControlScript;

/// <summary>
/// Owns every instance of the runtime: starts them (after the trust check), finds them and stops them.
/// </summary>
internal interface IInstanceManager : IAsyncDisposable
{
    /// <summary>
    /// Occurs after an instance was created and started running.
    /// </summary>
    event Action<IInstance>? Started;

    /// <summary>
    /// Occurs after an instance ended.
    /// </summary>
    event Action<IInstance>? Stopped;

    /// <summary>
    /// Gets the name of the runtime, <c>default</c> unless named.
    /// </summary>
    string RuntimeName { get; }

    /// <summary>
    /// Gets whether the runtime is headless: its windows render only offscreen, it never approves anything by itself and it denies the risky permissions.
    /// </summary>
    bool IsHeadless { get; }

    /// <summary>
    /// Gets the instances that are running or ended recently, oldest first.
    /// </summary>
    IReadOnlyList<IInstance> Instances { get; }

    /// <summary>
    /// Gets the trust operations of the runtime.
    /// </summary>
    ITrustService Trust { get; }

    /// <summary>
    /// Starts an instance: loads and analyzes the file, checks trust (asking for approval when needed), creates the instance and returns it once it is running. <c>Main</c> may still be running.
    /// </summary>
    /// <param name="request">What to start.</param>
    /// <param name="cancellation">Cancels the start.</param>
    /// <returns>The instance. A singleton that is already running is reloaded and returned instead of starting another.</returns>
    /// <exception cref="InstanceStartException">The start failed: diagnostics, a declined approval, a missing file or a limit.</exception>
    ValueTask<IInstance> Start(StartRequest request, CancellationToken cancellation = default);

    /// <summary>
    /// Finds an instance by identifier or name.
    /// </summary>
    /// <param name="idOrName">The identifier or name.</param>
    /// <returns>The instance, or <see langword="null" />.</returns>
    IInstance? Find(string idOrName);

    /// <summary>
    /// Finds every instance matching an identifier, a name or the path of an entry file.
    /// </summary>
    /// <param name="target">The identifier, name or file.</param>
    /// <returns>The matches.</returns>
    IReadOnlyList<IInstance> FindAll(string target);

    /// <summary>
    /// Removes an instance that has ended from the list, and with it everything it still holds in memory; a running one stays.
    /// </summary>
    /// <param name="instance">The instance.</param>
    void Forget(IInstance instance);

    /// <summary>
    /// Stops every instance.
    /// </summary>
    /// <param name="cancellation">Stops waiting.</param>
    /// <returns>A task completing when all instances ended.</returns>
    ValueTask StopAll(CancellationToken cancellation = default);

    /// <summary>
    /// Creates instance managers.
    /// </summary>
    interface IFactory
    {
        /// <summary>
        /// Creates a manager together with the host services, trust store and window hosts it needs.
        /// </summary>
        /// <param name="options">What the manager is built from.</param>
        /// <returns>The manager. Disposing it stops every instance and the window hosts.</returns>
        IInstanceManager Create(InstanceManagerOptions options);
    }

    /// <summary>
    /// The default factory.
    /// </summary>
    sealed class Factory : IFactory
    {
        /// <inheritdoc />
        public IInstanceManager Create(InstanceManagerOptions options)
            => new InstanceManager(options);
    }
}

/// <inheritdoc />
internal sealed class InstanceManager : IInstanceManager
{
    /// <summary>
    /// Builds the runtime services and an empty manager.
    /// </summary>
    /// <param name="options">What the manager is built from.</param>
    public InstanceManager(InstanceManagerOptions options)
    {
        this.options = options;
        IRuntimeFolders folders = options.Folders ?? new SystemRuntimeFolders();
        IClock clock = options.Clock ?? new SystemClock();
        IInstanceContextRouter router = options.Router ?? new InstanceContextRouter();
        IHostServices host = options.Host ?? new HostServices(folders, clock, options.RuntimeName, accessor: router);
        IWindowHostProvider hosts = options.Hosts ?? new WindowHostProvider();
        IPermissionCatalog catalog = new PermissionCatalog();
        ITrustStore store = new TrustStore(folders, options.RuntimeName, catalog);
        ITrustEvaluator evaluator = new TrustEvaluator(store, clock);
        IApprovalPrompt approval = options.Approval ?? new ApprovalDialog(hosts);
        this.hosts = hosts;
        Trust = new TrustService(store, evaluator, approval, catalog, new SystemPathContext(), options.Headless);
        services = new InstanceServices
        {
            Options = options,
            Host = host,
            Router = router,
            Clock = clock,
            Hosts = hosts,
            Trust = evaluator,
            Approval = approval,
            Grants = new GrantFactory(catalog, options.Headless, options.Allow),
            Names = new ApplicationNames(),
            Permissions = catalog,
            Store = store,
            LibraryDirectory = options.LibraryDirectory ?? Path.Combine(folders.ConfigurationHome, "ctrl", "lib"),
            Manager = this,
            Memory = new MemoryMeter(),
        };
    }

    private readonly InstanceManagerOptions options;
    private readonly InstanceServices services;
    private readonly IWindowHostProvider hosts;
    private readonly List<Instance> instances = [];
    private readonly Lock gate = new();
    private readonly int maximumChildren = 64;
    private readonly int maximumDepth = 4;
    private readonly int retained = 100;
    private int counter;
    private int stopping;

    /// <inheritdoc />
    public event Action<IInstance>? Started;

    /// <inheritdoc />
    public event Action<IInstance>? Stopped;

    /// <inheritdoc />
    public string RuntimeName => options.RuntimeName;

    /// <inheritdoc />
    public bool IsHeadless => options.Headless;

    /// <inheritdoc />
    public IReadOnlyList<IInstance> Instances
    {
        get
        {
            lock (gate)
            {
                return [.. instances];
            }
        }
    }

    /// <inheritdoc />
    public ITrustService Trust { get; }

    /// <inheritdoc />
    public async ValueTask<IInstance> Start(StartRequest request, CancellationToken cancellation = default)
    {
        if (Volatile.Read(ref stopping) == 1)
        {
            throw new InstanceStartException(InstanceStartFailure.LimitExceeded, "The runtime is shutting down");
        }

        CheckLimits(request);
        Instance instance = new(services, $"i{Interlocked.Increment(ref counter)}", request);
        lock (gate)
        {
            instances.Add(instance);
        }

        try
        {
            await instance.Load(cancellation);
            if (instance.Application?.Singleton == true && FindRunning(instance) is Instance existing)
            {
                await instance.Discard();
                Remove(instance);
                await existing.Reload(cancellation);
                existing.UiRuntime?.Windows.Registry.Windows.LastOrDefault()?.Surface?.Focus();
                return existing;
            }

            instance.Changed += OnChanged;
            request.Beginning?.Invoke(instance.Id);
            await instance.Begin(cancellation);
        }
        catch
        {
            instance.Changed -= OnChanged;
            await instance.Discard();
            Remove(instance);
            throw;
        }

        Started?.Invoke(instance);
        Prune();
        return instance;
    }

    /// <inheritdoc />
    public IInstance? Find(string idOrName)
        => Instances.LastOrDefault(instance => instance.Id == idOrName && IsRunning(instance)) ?? Instances.LastOrDefault(instance => instance.Name == idOrName && IsRunning(instance)) ?? Instances.LastOrDefault(instance => instance.Id == idOrName || instance.Name == idOrName);

    /// <inheritdoc />
    public IReadOnlyList<IInstance> FindAll(string target)
    {
        string path = Path.GetFullPath(target);
        return [.. Instances.Where(instance => instance.Id == target || instance.Name == target || instance.File == path)];
    }

    /// <inheritdoc />
    public void Forget(IInstance instance)
    {
        if (instance is Instance own && !IsRunning(own))
        {
            Remove(own);
        }
    }

    /// <inheritdoc />
    public async ValueTask StopAll(CancellationToken cancellation = default)
    {
        foreach (IInstance instance in Instances.Where(IsRunning))
        {
            await instance.Stop(cancellation);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        Interlocked.Exchange(ref stopping, 1);
        await StopAll();
        await hosts.DisposeAsync();
    }

    private bool IsRunning(IInstance instance)
        => instance.Status is InstanceStatus.Starting or InstanceStatus.Running or InstanceStatus.Stopping;

    private Instance? FindRunning(Instance candidate)
    {
        lock (gate)
        {
            return instances.FirstOrDefault(instance => !ReferenceEquals(instance, candidate) && instance.File == candidate.File && instance.Application?.Singleton == true && IsRunning(instance));
        }
    }

    private void CheckLimits(StartRequest request)
    {
        if (request.Parent is IInstanceFamily parent)
        {
            if (parent.Depth + 1 > maximumDepth)
            {
                throw new InstanceStartException(InstanceStartFailure.LimitExceeded, $"Instances may nest at most {maximumDepth} deep");
            }

            if (parent.LiveChildren >= maximumChildren)
            {
                throw new InstanceStartException(InstanceStartFailure.LimitExceeded, $"An instance may start at most {maximumChildren} children");
            }
        }
    }

    private void Remove(Instance instance)
    {
        lock (gate)
        {
            instances.Remove(instance);
        }
    }

    private void OnChanged(IInstance instance)
    {
        if (instance.Status is InstanceStatus.Stopped or InstanceStatus.Failed)
        {
            Stopped?.Invoke(instance);
        }
    }

    private void Prune()
    {
        lock (gate)
        {
            List<Instance> ended = [.. instances.Where(instance => !IsRunning(instance))];
            foreach (Instance old in ended.Take(Math.Max(0, ended.Count - retained)))
            {
                instances.Remove(old);
            }
        }
    }
}
