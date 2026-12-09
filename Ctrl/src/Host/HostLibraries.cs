namespace Markwardt.ControlScript;

/// <summary>
/// Registers every host library: file system, data format files, process, http, database, data store, storage, system, environment, console, log and streams.
/// </summary>
/// <param name="libraries">The libraries, in registration order.</param>
internal sealed class HostLibraries(IReadOnlyList<IBuiltinLibrary> libraries) : IBuiltinLibrary
{
    /// <summary>
    /// Gets the libraries in registration order.
    /// </summary>
    public IReadOnlyList<IBuiltinLibrary> Libraries { get; } = libraries;

    /// <inheritdoc />
    public void Register(IBuiltinRegistry registry)
    {
        foreach (IBuiltinLibrary library in Libraries)
        {
            library.Register(registry);
        }
    }
}
