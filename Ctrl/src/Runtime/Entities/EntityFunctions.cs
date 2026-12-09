namespace Markwardt.ControlScript;

/// <summary>
/// Builds the function values entity members return.
/// </summary>
internal interface IEntityFunctions
{
    /// <summary>
    /// Creates a function value that runs a synchronous action.
    /// </summary>
    /// <param name="name">The function name.</param>
    /// <param name="action">The action.</param>
    /// <returns>The function.</returns>
    FunctionValue Create(string name, Action action);

    /// <summary>
    /// Creates a function value that runs an asynchronous action.
    /// </summary>
    /// <param name="name">The function name.</param>
    /// <param name="action">The action.</param>
    /// <returns>The function.</returns>
    FunctionValue Create(string name, Func<CancellationToken, ValueTask> action);
}

/// <inheritdoc />
internal sealed class EntityFunctions : IEntityFunctions
{
    /// <inheritdoc />
    public FunctionValue Create(string name, Action action)
        => new(new NativeCallable(name, (_, _) =>
        {
            action();
            return ValueTask.FromResult<ScriptValue>(NullValue.Instance);
        }));

    /// <inheritdoc />
    public FunctionValue Create(string name, Func<CancellationToken, ValueTask> action)
        => new(new NativeCallable(name, async (_, cancellation) =>
        {
            await action(cancellation);
            return NullValue.Instance;
        }));
}
