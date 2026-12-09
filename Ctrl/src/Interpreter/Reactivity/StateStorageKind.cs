namespace Markwardt.ControlScript;

/// <summary>
/// How a state is stored.
/// </summary>
internal enum StateStorageKind
{
    /// <summary>
    /// Kept between runs in the application's storage.
    /// </summary>
    Persisted,

    /// <summary>
    /// Kept in the machine data store under a key that every script declaring it shares.
    /// </summary>
    Shared,

    /// <summary>
    /// Kept in the protected secret store and never printed.
    /// </summary>
    Secret,
}
