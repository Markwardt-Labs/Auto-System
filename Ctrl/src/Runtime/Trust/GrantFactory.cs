namespace Markwardt.ControlScript;

/// <summary>
/// Builds the permission grant of an instance from what its file declares, the ceiling of its trusted folder, its parent and the policy of the runtime.
/// </summary>
internal interface IGrantFactory
{
    /// <summary>
    /// Builds a grant.
    /// </summary>
    /// <param name="application">The evaluated <c>application</c> entity, or <see langword="null" />.</param>
    /// <param name="decision">The trust decision.</param>
    /// <param name="request">The start request.</param>
    /// <param name="storageName">The storage name of the application.</param>
    /// <returns>The grant.</returns>
    PermissionGrant Create(ApplicationDefinition? application, TrustDecision decision, StartRequest request, string storageName);

    /// <summary>
    /// Narrows an existing grant for a hot reload: the new version may use what the old grant allowed and no more.
    /// </summary>
    /// <param name="current">The running grant.</param>
    /// <param name="application">The new <c>application</c> entity.</param>
    /// <returns>The narrowed grant, which keeps the old ceiling and denials.</returns>
    PermissionGrant Narrow(PermissionGrant current, ApplicationDefinition? application);
}

/// <inheritdoc />
/// <param name="catalog">The permission names.</param>
/// <param name="headless">Whether the runtime is headless.</param>
/// <param name="allow">The permissions a headless runtime was started to allow.</param>
internal sealed class GrantFactory(IPermissionCatalog catalog, bool headless, IReadOnlySet<string> allow) : IGrantFactory
{
    /// <inheritdoc />
    public PermissionGrant Create(ApplicationDefinition? application, TrustDecision decision, StartRequest request, string storageName)
    {
        IReadOnlySet<string>? declared = application?.Permissions?.Select(member => member.Name).ToHashSet(StringComparer.Ordinal);
        IReadOnlySet<string>? ceiling = Intersect(decision.Ceiling, request.Ceiling);
        HashSet<string> denied = [];
        if (headless || request.Headless)
        {
            IReadOnlySet<string> allowed = request.Allow ?? allow;
            denied.UnionWith(catalog.HeadlessDenied.Where(permission => !allowed.Contains(permission) && !allow.Contains(permission) && !decision.Extra.Contains(permission)));
        }

        return new PermissionGrant { Permissions = declared, Ceiling = ceiling, Denied = denied, Paths = application?.Paths, StorePaths = application?.StorePaths, ApplicationName = storageName };
    }

    /// <inheritdoc />
    public PermissionGrant Narrow(PermissionGrant current, ApplicationDefinition? application)
        => current with { Paths = application?.Paths, StorePaths = application?.StorePaths };

    private IReadOnlySet<string>? Intersect(IReadOnlySet<string>? first, IReadOnlySet<string>? second)
        => first is null ? second : second is null ? first : first.Where(second.Contains).ToHashSet(StringComparer.Ordinal);
}
