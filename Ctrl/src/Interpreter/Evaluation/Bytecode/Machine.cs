namespace Markwardt.ControlScript;

/// <summary>
/// The memory of the virtual machine for one run: a stack of calls with their registers, cells and iterators, kept to be used again.
/// </summary>
internal sealed class Machine
{
    private Activation[] activations = new Activation[8];
    private Slot[] registers = new Slot[32];
    private Variable?[] cells = new Variable?[8];
    private object?[] iterators = new object?[4];

    /// <summary>
    /// Gets the registers of all calls.
    /// </summary>
    public Slot[] Registers => registers;

    /// <summary>
    /// Gets the variable cells of all calls.
    /// </summary>
    public Variable?[] Cells => cells;

    /// <summary>
    /// Gets the iterators of all calls: enumerators and streams.
    /// </summary>
    public object?[] Iterators => iterators;

    /// <summary>
    /// Gets how many calls are running.
    /// </summary>
    public int Depth { get; private set; }

    /// <summary>
    /// Gets the innermost call.
    /// </summary>
    public Activation Top => activations[Depth - 1];

    /// <summary>
    /// Gets the frame of whoever started the run.
    /// </summary>
    public ExecutionFrame? Caller { get; set; }

    /// <summary>
    /// Gets or sets the arguments object that calls of built-ins which keep no reference to it share.
    /// </summary>
    public BoundArguments? Arguments { get; set; }

    /// <summary>
    /// Gets or sets the token of the task.
    /// </summary>
    public CancellationToken Cancellation { get; set; }

    /// <summary>
    /// Gets or sets the result of the outermost call.
    /// </summary>
    public Slot Result { get; set; } = Slot.Null;

    /// <summary>
    /// Gets or sets whether the interpreter is running syntax for the innermost call, so that it keeps track of the position itself.
    /// </summary>
    public bool IsInterpreting { get; set; }

    /// <summary>
    /// Gets or sets the register that takes the value or item being waited for.
    /// </summary>
    public int Target { get; set; }

    /// <summary>
    /// Gets or sets the value being waited for.
    /// </summary>
    public ValueTask<ScriptValue> PendingValue { get; set; }

    /// <summary>
    /// Gets or sets the interpreted syntax being waited for.
    /// </summary>
    public ValueTask<Flow> PendingFlow { get; set; }

    /// <summary>
    /// Gets or sets the stream item being waited for.
    /// </summary>
    public ValueTask<ScriptValue?> PendingItem { get; set; }

    /// <summary>
    /// Gets or sets the closing stream being waited for.
    /// </summary>
    public ValueTask PendingClose { get; set; }

    /// <summary>
    /// Gets the call at a depth, the outermost being 0.
    /// </summary>
    /// <param name="depth">The depth.</param>
    /// <returns>The call.</returns>
    public Activation At(int depth)
        => activations[depth];

    /// <summary>
    /// Adds a call, with empty registers.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="code">Its compiled body.</param>
    /// <returns>The call.</returns>
    public Activation Push(ScriptFunction function, CompiledBody code)
    {
        Activation? caller = Depth == 0 ? null : Top;
        if (Depth == activations.Length)
        {
            Grow(ref activations, Depth + 1);
        }

        Activation activation = activations[Depth] ??= new Activation();
        activation.Function = function;
        activation.Code = code;
        activation.Next = 0;
        activation.Registers = caller is null ? 0 : caller.Registers + caller.Code.Registers;
        activation.Cells = caller is null ? 0 : caller.Cells + caller.Code.Cells;
        activation.Iterators = caller is null ? 0 : caller.Iterators + caller.Code.Iterators;
        activation.Frame = null;
        Grow(ref registers, activation.Registers + code.Registers);
        Grow(ref cells, activation.Cells + code.Cells);
        Grow(ref iterators, activation.Iterators + code.Iterators);
        Depth++;
        return activation;
    }

    /// <summary>
    /// Removes the innermost call and drops what it held.
    /// </summary>
    public void Pop()
    {
        Activation activation = Top;
        CompiledBody code = activation.Code;
        registers.AsSpan(activation.Registers, code.Registers).Clear();
        if (code.Cells > 0)
        {
            cells.AsSpan(activation.Cells, code.Cells).Clear();
        }

        if (code.Iterators > 0)
        {
            iterators.AsSpan(activation.Iterators, code.Iterators).Clear();
        }

        activation.Function = null!;
        activation.Code = null!;
        activation.Scope = null!;
        activation.Frame = null;
        Depth--;
    }

    /// <summary>
    /// Empties the machine for its next run.
    /// </summary>
    public void Reset()
    {
        while (Depth > 0)
        {
            Pop();
        }

        Arguments?.Release();
        Caller = null;
        Cancellation = default;
        Result = Slot.Null;
        IsInterpreting = false;
        PendingValue = default;
        PendingFlow = default;
        PendingItem = default;
        PendingClose = default;
    }

    private void Grow<T>(ref T[] array, int needed)
    {
        if (array.Length < needed)
        {
            Array.Resize(ref array, Math.Max(needed, array.Length * 2));
        }
    }
}
