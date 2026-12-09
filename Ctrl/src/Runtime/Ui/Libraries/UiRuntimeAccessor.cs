namespace Markwardt.ControlScript;

/// <summary>
/// Finds the UI runtime of the instance that is running the current library call. The instance manager enters an instance's runtime around the code it evaluates, as it does for the host context.
/// </summary>
internal interface IUiRuntimeAccessor
{
    /// <summary>
    /// Gets the runtime of the instance running the current call.
    /// </summary>
    /// <exception cref="InvalidOperationException">No instance is running.</exception>
    IUiRuntime Current { get; }

    /// <summary>
    /// Makes a runtime current for the calling flow of execution until the returned scope is disposed.
    /// </summary>
    /// <param name="runtime">The runtime.</param>
    /// <returns>The scope that restores the previous runtime.</returns>
    IDisposable Enter(IUiRuntime runtime);
}

/// <summary>
/// The default accessor, keeping the current runtime in an <see cref="AsyncLocal{T}"/> and falling back to a fixed runtime for a host that runs one instance.
/// </summary>
internal sealed class UiRuntimeAccessor : IUiRuntimeAccessor
{
    private readonly AsyncLocal<IUiRuntime?> current = new();

    /// <summary>
    /// Gets or sets the runtime used when none was entered, which a host that runs a single instance sets once.
    /// </summary>
    public IUiRuntime? Fallback { get; set; }

    /// <inheritdoc />
    public IUiRuntime Current => current.Value ?? Fallback ?? throw new InvalidOperationException("No instance is running on this call");

    /// <inheritdoc />
    public IDisposable Enter(IUiRuntime runtime)
    {
        IUiRuntime? previous = current.Value;
        current.Value = runtime;
        return new ActionDisposable(() => current.Value = previous);
    }
}
