namespace Markwardt.ControlScript;

/// <summary>
/// Finds the instance that is running the current host call. The runtime enters an instance's context around everything it evaluates, and the context flows through asynchronous calls.
/// </summary>
internal interface IInstanceContextAccessor
{
    /// <summary>
    /// Gets the context of the instance running the current call.
    /// </summary>
    /// <exception cref="InvalidOperationException">No instance is running.</exception>
    IInstanceContext Current { get; }

    /// <summary>
    /// Makes a context current for the calling flow of execution until the returned scope is disposed.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <returns>The scope that restores the previous context.</returns>
    IDisposable Enter(IInstanceContext context);
}

/// <summary>
/// The default accessor, keeping the current context in an <see cref="AsyncLocal{T}"/>.
/// </summary>
internal sealed class InstanceContextAccessor : IInstanceContextAccessor
{
    private readonly AsyncLocal<IInstanceContext?> current = new();

    /// <inheritdoc />
    public IInstanceContext Current => current.Value ?? throw new InvalidOperationException("No instance is running on this call");

    /// <inheritdoc />
    public IDisposable Enter(IInstanceContext context)
    {
        IInstanceContext? previous = current.Value;
        current.Value = context;
        return new Restore(current, previous);
    }

    private sealed class Restore(AsyncLocal<IInstanceContext?> local, IInstanceContext? previous) : IDisposable
    {
        public void Dispose()
            => local.Value = previous;
    }
}
