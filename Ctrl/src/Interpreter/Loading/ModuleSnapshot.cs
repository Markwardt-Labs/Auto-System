namespace Markwardt.ControlScript;

/// <summary>
/// One module read once into memory: the text that was hashed is the text that was parsed and is the only text that ever runs.
/// </summary>
internal sealed record ModuleSnapshot
{
    /// <summary>
    /// Gets the resolved absolute path of the module.
    /// </summary>
    public required string Path { get; init; }

    /// <summary>
    /// Gets the SHA-256 of the file bytes as lowercase hexadecimal, the key of the trust check.
    /// </summary>
    public required string Hash { get; init; }

    /// <summary>
    /// Gets the decoded text, without a byte order mark.
    /// </summary>
    public required string Text { get; init; }
}
