namespace Markwardt.ControlScript;

/// <summary>
/// The permission names the runtime reasons about.
/// </summary>
internal interface IPermissionCatalog
{
    /// <summary>
    /// Gets every member of the <c>Permission</c> enumeration.
    /// </summary>
    IReadOnlySet<string> All { get; }

    /// <summary>
    /// Gets the permissions a headless runtime denies unless it was started with <c>--allow</c>.
    /// </summary>
    IReadOnlySet<string> HeadlessDenied { get; }

    /// <summary>
    /// Gets the ceiling of a trusted directory that gives none.
    /// </summary>
    IReadOnlySet<string> DefaultCeiling { get; }

    /// <summary>
    /// Computes what an instance may do from its gate: every permission it holds.
    /// </summary>
    /// <param name="gate">The gate.</param>
    /// <returns>The effective permissions.</returns>
    IReadOnlySet<string> Effective(IPermissionGate gate);
}

/// <inheritdoc />
internal sealed class PermissionCatalog : IPermissionCatalog
{
    /// <inheritdoc />
    public IReadOnlySet<string> All { get; } = BuiltinEnumerations.Permission.Members.Select(member => member.Name).ToHashSet(StringComparer.Ordinal);

    /// <inheritdoc />
    public IReadOnlySet<string> HeadlessDenied { get; } = new HashSet<string>(["ControlInput", "CaptureScreen", "ClipboardRead", "ClipboardWrite", "GlobalHotkeys", "Power", "Dbus", "Compositor", "Agents"], StringComparer.Ordinal);

    /// <inheritdoc />
    public IReadOnlySet<string> DefaultCeiling { get; } = new HashSet<string>(["Network", "ReadFiles"], StringComparer.Ordinal);

    /// <inheritdoc />
    public IReadOnlySet<string> Effective(IPermissionGate gate)
        => All.Where(gate.Has).ToHashSet(StringComparer.Ordinal);
}
