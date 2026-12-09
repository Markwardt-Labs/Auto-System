namespace Markwardt.ControlScript;

/// <summary>
/// One module of the graph an approval covers.
/// </summary>
internal sealed record ApprovalModule
{
    /// <summary>
    /// Gets the resolved absolute path.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the SHA-256 of the content as lowercase hexadecimal.
    /// </summary>
    public required string Hash { get; init; }

    /// <summary>
    /// Gets whether the module is already trusted (by hash or by directory) and needs no approval of its own.
    /// </summary>
    public required bool IsTrusted { get; init; }
}
