namespace Markwardt.ControlScript;

/// <summary>
/// The table that maps protocol method names to handlers.
/// </summary>
internal interface IIpcMethodTable
{
    /// <summary>
    /// Gets the registered method names, sorted.
    /// </summary>
    IReadOnlyList<string> Methods { get; }

    /// <summary>
    /// Registers a handler.
    /// </summary>
    /// <param name="method">The method name.</param>
    /// <param name="handler">The handler.</param>
    /// <exception cref="InvalidOperationException">The method is already registered.</exception>
    void Register(string method, IpcHandler handler);

    /// <summary>
    /// Finds a handler.
    /// </summary>
    /// <param name="method">The method name.</param>
    /// <returns>The handler, or null.</returns>
    IpcHandler? Find(string method);
}

/// <inheritdoc />
internal sealed class IpcMethodTable : IIpcMethodTable
{
    private readonly Dictionary<string, IpcHandler> handlers = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public IReadOnlyList<string> Methods => [.. handlers.Keys.Order(StringComparer.Ordinal)];

    /// <inheritdoc />
    public void Register(string method, IpcHandler handler)
    {
        if (!handlers.TryAdd(method, handler))
        {
            throw new InvalidOperationException($"The method {method} is registered twice");
        }
    }

    /// <inheritdoc />
    public IpcHandler? Find(string method)
        => handlers.GetValueOrDefault(method);
}
