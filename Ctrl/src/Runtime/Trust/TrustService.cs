namespace Markwardt.ControlScript;

/// <summary>
/// The operations behind <c>ctrl trust</c>. Nothing here approves anything by itself: adding a file or folder asks the runtime's approval prompt.
/// </summary>
internal interface ITrustService
{
    /// <summary>
    /// Lists the hash approvals of this runtime.
    /// </summary>
    /// <returns>The records.</returns>
    IReadOnlyList<TrustRecord> List();

    /// <summary>
    /// Lists the trusted directories of the configuration.
    /// </summary>
    /// <returns>The directories.</returns>
    IReadOnlyList<TrustedDirectory> Directories();

    /// <summary>
    /// Registers a request for approval of a file (every module of its import graph) or a folder, which the user confirms in the runtime's own dialog.
    /// </summary>
    /// <param name="fileOrDirectory">The file or folder.</param>
    /// <param name="cancellation">Cancels the request.</param>
    /// <returns>Whether the user approved, which for a folder only means the request was understood: a folder is added to the configuration by the user, never by a command.</returns>
    /// <exception cref="InstanceStartException">The file does not exist or does not load.</exception>
    ValueTask<bool> Add(string fileOrDirectory, CancellationToken cancellation = default);

    /// <summary>
    /// Removes approvals by hash or by path.
    /// </summary>
    /// <param name="hashOrPath">A hash, a hash prefix or a path.</param>
    /// <param name="cancellation">Cancels the removal.</param>
    /// <returns>How many records were removed.</returns>
    ValueTask<int> Remove(string hashOrPath, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="store">The trust store.</param>
/// <param name="evaluator">The trust evaluator.</param>
/// <param name="prompt">Asks the user.</param>
/// <param name="catalog">The permission names.</param>
/// <param name="paths">Resolves symbolic links.</param>
/// <param name="headless">Whether the runtime is headless and never approves anything by itself.</param>
internal sealed class TrustService(ITrustStore store, ITrustEvaluator evaluator, IApprovalPrompt prompt, IPermissionCatalog catalog, IPathContext paths, bool headless) : ITrustService
{
    /// <inheritdoc />
    public IReadOnlyList<TrustRecord> List()
        => store.Records;

    /// <inheritdoc />
    public IReadOnlyList<TrustedDirectory> Directories()
        => store.Directories;

    /// <inheritdoc />
    public async ValueTask<bool> Add(string fileOrDirectory, CancellationToken cancellation = default)
    {
        string full = paths.ResolveSymbolicLinks(Path.GetFullPath(fileOrDirectory, paths.WorkingDirectory));
        if (Directory.Exists(full))
        {
            return await AddDirectory(full, cancellation);
        }

        if (!File.Exists(full))
        {
            throw new InstanceStartException(InstanceStartFailure.NotFound, $"The file '{full}' does not exist");
        }

        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        IAnalyzer analyzer = new IAnalyzer.Factory().Create(registry, new FileModuleSource());
        AnalysisResult analysis = await analyzer.Analyze(full, new AnalysisOptions { IncludeWarnings = false }, cancellation);
        List<ModuleSnapshot> modules = [];
        foreach (ModuleInfo module in analysis.Modules.Reverse())
        {
            string path = paths.ResolveSymbolicLinks(module.Path);
            if (!File.Exists(path))
            {
                throw new InstanceStartException(InstanceStartFailure.NotFound, $"The module '{path}' does not exist");
            }

            byte[] bytes = await File.ReadAllBytesAsync(path, cancellation);
            modules.Add(new ModuleSnapshot { Path = path, Hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), Text = string.Empty });
        }

        TrustDecision decision = evaluator.Evaluate(modules, analysis.Permissions.Declared, new HashSet<string>());
        if (!decision.NeedsApproval)
        {
            return true;
        }

        if (headless)
        {
            return false;
        }

        ApprovalRequest request = new() { File = full, Modules = decision.Modules, Declared = analysis.Permissions.Declared, Needed = analysis.Permissions.Required, HostCalls = [.. analysis.Permissions.Needs.Select(need => $"{need.Permission}: {need.Source}")], Reason = decision.Reason };
        if (!await prompt.Ask(request, cancellation))
        {
            return false;
        }

        await evaluator.Approve(decision, modules[^1].Path, cancellation);
        return true;
    }

    /// <inheritdoc />
    public async ValueTask<int> Remove(string hashOrPath, CancellationToken cancellation = default)
        => await store.Remove(hashOrPath, cancellation);

    private async ValueTask<bool> AddDirectory(string directory, CancellationToken cancellation = default)
    {
        if (headless || !store.IsAcceptableDirectory(directory))
        {
            return false;
        }

        ApprovalRequest request = new() { File = directory, Modules = [], Reason = $"Run every script in this folder without asking, up to {string.Join(", ", catalog.DefaultCeiling.Order(StringComparer.Ordinal))}" };
        if (!await prompt.Ask(request, cancellation))
        {
            return false;
        }

        await store.AddDirectory(new TrustedDirectory { Path = directory.TrimEnd('/'), MaximumPermissions = [.. catalog.DefaultCeiling.Order(StringComparer.Ordinal)] }, cancellation);
        return true;
    }
}
