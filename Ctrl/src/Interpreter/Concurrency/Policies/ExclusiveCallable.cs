namespace Markwardt.ControlScript;

/// <summary>
/// <c>@Exclusive</c>: while a call is running, including while it is suspended, further calls are ignored and return <c>null</c>.
/// </summary>
/// <param name="inner">The wrapped function.</param>
internal sealed class ExclusiveCallable(IScriptCallable inner) : IScriptCallable
{
    private int running;

    /// <inheritdoc />
    public string Name => inner.Name;

    /// <inheritdoc />
    public async ValueTask<ScriptValue> Invoke(CallArguments arguments, CancellationToken cancellation = default)
    {
        if (Interlocked.CompareExchange(ref running, 1, 0) != 0)
        {
            return NullValue.Instance;
        }

        try
        {
            return await inner.Invoke(arguments, cancellation);
        }
        finally
        {
            Volatile.Write(ref running, 0);
        }
    }
}
