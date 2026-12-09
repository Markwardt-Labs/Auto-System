namespace Markwardt.ControlScript;

/// <summary>
/// A read a commit depends on: the commit fails if the key no longer has this version.
/// </summary>
/// <param name="Key">The key that was read.</param>
/// <param name="Version">The version that was seen, or <see langword="null" /> when the key was absent.</param>
internal sealed record StoreRead(string Key, long? Version);
