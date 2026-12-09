namespace Markwardt.ControlScript;

/// <summary>
/// Tracks the frame of the running call across asynchronous continuations, so a callback invoked by a built-in still knows its caller.
/// </summary>
internal interface ICallStack
{
    /// <summary>
    /// Gets or sets the frame of the running call.
    /// </summary>
    ExecutionFrame? Current { get; set; }
}

/// <summary>
/// The default call stack, backed by an ambient value that flows with the execution context.
/// </summary>
internal sealed class CallStack : ICallStack
{
    private readonly AsyncLocal<ExecutionFrame?> current = new();

    /// <inheritdoc />
    public ExecutionFrame? Current
    {
        get => current.Value;
        set => current.Value = value;
    }
}
