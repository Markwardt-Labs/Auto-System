namespace Markwardt.ControlScript;

/// <summary>
/// What the user is asked to approve: the modules of an import graph that are not trusted, with what the entry file declares and the host calls analysis found.
/// </summary>
internal sealed record ApprovalRequest
{
    /// <summary>
    /// Gets the absolute path of the entry file.
    /// </summary>
    public required string File { get; init; }

    /// <summary>
    /// Gets every module of the graph with its hash and whether it is already trusted.
    /// </summary>
    public required IReadOnlyList<ApprovalModule> Modules { get; init; }

    /// <summary>
    /// Gets the permissions the entry file declares, or <see langword="null" /> when it declares none and so asks for everything.
    /// </summary>
    public IReadOnlyList<string>? Declared { get; init; }

    /// <summary>
    /// Gets the permissions that analysis found the reachable code to need.
    /// </summary>
    public IReadOnlyList<string> Needed { get; init; } = [];

    /// <summary>
    /// Gets the host calls analysis found, as <c>Permission: Source</c> lines.
    /// </summary>
    public IReadOnlyList<string> HostCalls { get; init; } = [];

    /// <summary>
    /// Gets the extra permissions requested with <c>--allow</c>.
    /// </summary>
    public IReadOnlyList<string> Requested { get; init; } = [];

    /// <summary>
    /// Gets why approval is needed, for the dialog: an untrusted file, more permissions than the trusted folder's ceiling, or a reload that widens permissions.
    /// </summary>
    public required string Reason { get; init; }

    /// <summary>
    /// Gets whether the request comes from a hot reload of a running instance.
    /// </summary>
    public bool IsReload { get; init; }

    /// <summary>
    /// Gets a line diff against the last approved version of the entry file, or <see langword="null" /> when there is none.
    /// </summary>
    public string? Diff { get; init; }
}
