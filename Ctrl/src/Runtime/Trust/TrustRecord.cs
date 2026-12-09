namespace Markwardt.ControlScript;

/// <summary>
/// One approval recorded in the trust store: the content hash of a module that the user approved.
/// </summary>
internal sealed record TrustRecord
{
    /// <summary>
    /// Gets the SHA-256 of the module bytes as lowercase hexadecimal.
    /// </summary>
    public required string Hash { get; init; }

    /// <summary>
    /// Gets the path the module had when it was approved, for display and for the diff against the next version.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets when the approval was given.
    /// </summary>
    public required DateTimeOffset ApprovedAt { get; init; }

    /// <summary>
    /// Gets the permissions that were approved for the module as an entry file (<c>--allow</c> extras of a headless runtime included), or <see langword="null" /> for what the file itself declares.
    /// </summary>
    public IReadOnlyList<string>? Permissions { get; init; }
}
