namespace Markwardt.ControlScript;

/// <summary>
/// What the trust check concluded about an import graph.
/// </summary>
internal sealed record TrustDecision
{
    /// <summary>
    /// Gets every module with its trust state.
    /// </summary>
    public required IReadOnlyList<ApprovalModule> Modules { get; init; }

    /// <summary>
    /// Gets whether the user has to approve before anything runs.
    /// </summary>
    public required bool NeedsApproval { get; init; }

    /// <summary>
    /// Gets why approval is needed, or an empty string.
    /// </summary>
    public string Reason { get; init; } = string.Empty;

    /// <summary>
    /// Gets the permission ceiling of the folder the entry file lives in, or <see langword="null" /> when the entry file is trusted by hash and has no ceiling.
    /// </summary>
    public IReadOnlySet<string>? Ceiling { get; init; }

    /// <summary>
    /// Gets the extra permissions that were approved or requested for the entry file.
    /// </summary>
    public IReadOnlySet<string> Extra { get; init; } = new HashSet<string>();

    /// <summary>
    /// Gets whether every module of the script lies in a system folder.
    /// </summary>
    public bool IsSystem { get; init; }
}
