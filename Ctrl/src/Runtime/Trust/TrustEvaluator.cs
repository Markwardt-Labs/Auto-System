#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the runtime runs on

namespace Markwardt.ControlScript;

/// <summary>
/// Decides whether an import graph may run: every module is checked on its own, by content hash or by trusted directory, and trust is never transitive.
/// </summary>
internal interface ITrustEvaluator
{
    /// <summary>
    /// Evaluates a snapshot.
    /// </summary>
    /// <param name="modules">The modules of the graph, the entry last.</param>
    /// <param name="declared">The permissions the entry file declares, or <see langword="null" /> when it declares none.</param>
    /// <param name="requested">The extra permissions requested with <c>--allow</c>.</param>
    /// <returns>The decision.</returns>
    TrustDecision Evaluate(IReadOnlyList<ModuleSnapshot> modules, IReadOnlyList<string>? declared, IReadOnlySet<string> requested);

    /// <summary>
    /// Records the approval of every untrusted module of a decision.
    /// </summary>
    /// <param name="decision">The decision that was approved.</param>
    /// <param name="entryPath">The entry file.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>A task completing when the approvals are saved.</returns>
    ValueTask Approve(TrustDecision decision, string entryPath, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">The trust store.</param>
/// <param name="clock">The clock for approval times.</param>
internal sealed class TrustEvaluator(ITrustStore store, IClock clock) : ITrustEvaluator
{
    /// <inheritdoc />
    public TrustDecision Evaluate(IReadOnlyList<ModuleSnapshot> modules, IReadOnlyList<string>? declared, IReadOnlySet<string> requested)
    {
        IReadOnlyList<TrustedDirectory> directories = store.Directories;
        List<ApprovalModule> results = [];
        TrustedDirectory? entryDirectory = null;
        bool isSystem = true;
        TrustRecord? entryRecord = null;
        foreach (ModuleSnapshot module in modules)
        {
            TrustRecord? record = store.Find(module.Hash);
            TrustedDirectory? directory = IsWritableByOthers(module.Path) ? null : directories.FirstOrDefault(candidate => module.Path.StartsWith(candidate.Path + "/", StringComparison.Ordinal));
            isSystem &= directory is { IsSystem: true };
            results.Add(new ApprovalModule { Path = module.Path, Hash = module.Hash, IsTrusted = record is not null || directory is not null });
            if (ReferenceEquals(module, modules[^1]))
            {
                entryRecord = record;
                entryDirectory = directory;
            }
        }

        IReadOnlySet<string>? ceiling = entryRecord is null && entryDirectory is not null ? entryDirectory.MaximumPermissions.ToHashSet(StringComparer.Ordinal) : null;
        IReadOnlySet<string> approvedExtra = entryRecord?.Permissions?.ToHashSet(StringComparer.Ordinal) ?? new HashSet<string>();
        if (results.Exists(module => !module.IsTrusted))
        {
            return new TrustDecision { Modules = results, NeedsApproval = true, Reason = "The file or a module it imports is not trusted", Ceiling = ceiling, Extra = requested };
        }

        if (ceiling is not null && declared is not null && declared.Any(permission => !ceiling.Contains(permission)))
        {
            return new TrustDecision { Modules = results, NeedsApproval = true, Reason = $"The file declares more permissions than its trusted folder allows ({string.Join(", ", declared.Where(permission => !ceiling.Contains(permission)))})", Ceiling = ceiling, Extra = requested };
        }

        IEnumerable<string> missing = requested.Where(permission => !approvedExtra.Contains(permission) && (ceiling is null || !ceiling.Contains(permission)));
        if (requested.Count > 0 && missing.Any())
        {
            return new TrustDecision { Modules = results, NeedsApproval = true, Reason = $"Extra permissions were requested ({string.Join(", ", missing)})", Ceiling = ceiling, Extra = requested };
        }

        return new TrustDecision { Modules = results, NeedsApproval = false, Ceiling = ceiling, Extra = requested, IsSystem = isSystem && entryRecord is null };
    }

    private bool IsWritableByOthers(string path)
    {
        UnixFileMode others = UnixFileMode.GroupWrite | UnixFileMode.OtherWrite;
        try
        {
            string? folder = Path.GetDirectoryName(path);
            return (File.GetUnixFileMode(path) & others) != 0 || (folder is not null && (File.GetUnixFileMode(folder) & others) != 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }

    /// <inheritdoc />
    public async ValueTask Approve(TrustDecision decision, string entryPath, CancellationToken cancellation = default)
    {
        List<TrustRecord> records = [];
        foreach (ApprovalModule module in decision.Modules)
        {
            bool isEntry = module.Path == entryPath;
            if (module.IsTrusted && !isEntry)
            {
                continue;
            }

            records.Add(new TrustRecord { Hash = module.Hash, Path = module.Path, ApprovedAt = clock.Now, Permissions = isEntry && decision.Extra.Count > 0 ? [.. decision.Extra.Order(StringComparer.Ordinal)] : null });
        }

        await store.Add(records, cancellation);
    }
}
