namespace Markwardt.ControlScript;

/// <summary>
/// A write of a commit.
/// </summary>
/// <param name="Key">The key.</param>
/// <param name="Json">The new Json text, or <see langword="null" /> to remove the key.</param>
internal sealed record StoreWrite(string Key, string? Json);
