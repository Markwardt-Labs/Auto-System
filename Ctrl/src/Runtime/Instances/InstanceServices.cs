namespace Markwardt.ControlScript;

/// <summary>
/// The services every instance of a runtime shares.
/// </summary>
internal sealed record InstanceServices
{
    /// <summary>
    /// Gets the manager options.
    /// </summary>
    public required InstanceManagerOptions Options { get; init; }

    /// <summary>
    /// Gets the host libraries and stores.
    /// </summary>
    public required IHostServices Host { get; init; }

    /// <summary>
    /// Gets the router that resolves the current instance context.
    /// </summary>
    public required IInstanceContextRouter Router { get; init; }

    /// <summary>
    /// Gets the clock.
    /// </summary>
    public required IClock Clock { get; init; }

    /// <summary>
    /// Gets the window hosts.
    /// </summary>
    public required IWindowHostProvider Hosts { get; init; }

    /// <summary>
    /// Gets the trust evaluator.
    /// </summary>
    public required ITrustEvaluator Trust { get; init; }

    /// <summary>
    /// Gets the approval prompt.
    /// </summary>
    public required IApprovalPrompt Approval { get; init; }

    /// <summary>
    /// Gets the grant factory.
    /// </summary>
    public required IGrantFactory Grants { get; init; }

    /// <summary>
    /// Gets the application naming rules.
    /// </summary>
    public required IApplicationNames Names { get; init; }

    /// <summary>
    /// Gets the permission names.
    /// </summary>
    public required IPermissionCatalog Permissions { get; init; }

    /// <summary>
    /// Gets the trust store.
    /// </summary>
    public required ITrustStore Store { get; init; }

    /// <summary>
    /// Gets the shared library folder.
    /// </summary>
    public required string LibraryDirectory { get; init; }

    /// <summary>
    /// Gets the manager that owns the instances.
    /// </summary>
    public required IInstanceManager Manager { get; init; }

    /// <summary>
    /// Gets what measures the memory of an instance.
    /// </summary>
    public required IMemoryMeter Memory { get; init; }
}
