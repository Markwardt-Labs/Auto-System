namespace Markwardt.ControlScript;

internal sealed partial class Evaluator
{
    private readonly ConcurrentBag<Machine> machines = [];
    private IBytecodeCompiler? compiler;
    private Machine? spare;

    /// <summary>
    /// Gets or initializes whether function bodies are compiled to bytecode.
    /// </summary>
    public bool Compiles { get; init; } = true;

    private CompiledBody? Code(ScriptFunction function)
    {
        if (!Compiles)
        {
            return null;
        }

        if (!function.IsCompilationTried)
        {
            compiler ??= new BytecodeCompiler(this, new SyntaxWalker());
            function.Code = compiler.Compile(function.ParameterSyntaxes, function.Body, function.ExpressionBody, function.IsModuleLevel);
            function.IsCompilationTried = true;
        }

        return function.Code;
    }

    private ValueTask<ScriptValue> RunCompiled(ScriptFunction function, CompiledBody code, ScriptValue?[] values, CancellationToken cancellation = default)
        => Boxed(RunCompiled(function, code, values, default, default, 0, cancellation));

    private ValueTask<ScriptValue> Boxed(ValueTask<Slot> task)
        => task.IsCompletedSuccessfully ? new(task.GetAwaiter().GetResult().Value!) : Await(task);

    private async ValueTask<ScriptValue> Await(ValueTask<Slot> task)
        => (await task).Value!;

    // Not async, so that a body that never waits costs no state machine: callbacks run one for every item of a list.
    private ValueTask<Slot> RunCompiled(ScriptFunction function, CompiledBody code, ScriptValue?[]? values, Slot first, Slot second, int count, CancellationToken cancellation = default)
    {
        // A built-in that calls back for every item of a huge range has no loop or call of the script's own to end it at.
        if (interrupted.IsRaised)
        {
            throw Interrupted();
        }

        ExecutionFrame? previous = callStack.Current;
        Machine machine = Interlocked.Exchange(ref spare, null) ?? (machines.TryTake(out Machine? kept) ? kept : new Machine());
        machine.Caller = previous;
        machine.Cancellation = cancellation;
        try
        {
            Activation activation = Start(machine, function, code, -1);
            if (values is not null)
            {
                for (int index = 0; index < values.Length; index++)
                {
                    machine.Registers[activation.Registers + index] = Slot.From(values[index]);
                }
            }
            else
            {
                if (count > 0)
                {
                    machine.Registers[activation.Registers] = first;
                }

                if (count > 1)
                {
                    machine.Registers[activation.Registers + 1] = second;
                }
            }

            Pause pause = Step(machine);
            if (pause != Pause.Done)
            {
                // The rest runs with its own copy of the ambient values, so restoring them here does not disturb it.
                ValueTask<Slot> rest = Continue(machine, pause);
                Restore(previous);
                return rest;
            }

            Slot result = machine.Result;
            Restore(previous);
            Release(machine);
            return new(result);
        }
        catch (Exception exception)
        {
            ValueTask<Slot> failed = Continue(machine, Pause.Done, exception);
            Restore(previous);
            return failed;
        }
    }

    private async ValueTask<Slot> Continue(Machine machine, Pause pause, Exception? failure = null)
    {
        Exception? unrecovered = null;
        while (true)
        {
            try
            {
                if (failure is not null)
                {
                    Exception caught = failure;
                    failure = null;
                    if (!await Recover(machine, caught))
                    {
                        unrecovered = caught;
                        break;
                    }

                    pause = Step(machine);
                }

                switch (pause)
                {
                    case Pause.Done:
                        Slot result = machine.Result;
                        Release(machine);
                        return result;
                    case Pause.Value:
                        try
                        {
                            ScriptValue value = await machine.PendingValue;
                            machine.Registers[machine.Target] = Slot.From(value);
                        }
                        catch (FlowSignalException signal)
                        {
                            Follow(machine, signal.Flow);
                        }

                        machine.IsInterpreting = false;
                        break;
                    case Pause.Flow:
                        try
                        {
                            Follow(machine, await machine.PendingFlow);
                        }
                        catch (FlowSignalException signal)
                        {
                            Follow(machine, signal.Flow);
                        }

                        machine.IsInterpreting = false;
                        break;
                    case Pause.Item:
                        Take(machine, await machine.PendingItem);
                        break;
                    case Pause.Close:
                        await machine.PendingClose;
                        break;
                }

                pause = Step(machine);
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        }

        return await Unwind(machine, unrecovered!);
    }

    private TryRegion? FindRegion(CompiledBody code, int instruction, bool catchable)
    {
        foreach (TryRegion region in code.Regions)
        {
            if (region.Covers(instruction) && (region.FinallyTarget >= 0 || (catchable && region.CatchTarget >= 0)))
            {
                return region;
            }
        }

        return null;
    }

    // Looks for the innermost region that covers what was running, drops the calls inside it and goes on at its handler.
    private async ValueTask<bool> Recover(Machine machine, Exception exception)
    {
        bool catchable = exception is ScriptException or OperationCanceledException;
        int level = machine.Depth - 1;
        TryRegion? region = null;
        while (level >= 0)
        {
            Activation candidate = machine.At(level);
            region = FindRegion(candidate.Code, candidate.Next - 1, catchable);
            if (region is not null)
            {
                break;
            }

            level--;
        }

        if (region is null)
        {
            return false;
        }

        if (exception is ScriptException script)
        {
            FillTrace(script.Error, Materialize(machine));
        }

        while (machine.Depth - 1 > level)
        {
            await CloseIterators(machine, machine.Top, 0);
            machine.Pop();
        }

        Activation handler = machine.Top;
        await CloseIterators(machine, handler, region.IteratorBase);
        handler.Scope = (IScriptScope)machine.Iterators[handler.Iterators + region.ScopeSlot]!;
        bool caught = catchable && region.CatchTarget >= 0;
        Exception stored = exception;
        if (caught && exception is not ScriptException)
        {
            ScriptException converted = ScriptException.CancelledError("The task was cancelled");
            FillTrace(converted.Error, Materialize(machine));
            stored = converted;
        }

        machine.Iterators[handler.Iterators + region.ErrorSlot] = stored;
        handler.Next = caught ? region.CatchTarget : region.FinallyTarget;
        machine.IsInterpreting = false;
        return true;
    }

    private async ValueTask CloseIterators(Machine machine, Activation activation, int from)
    {
        for (int index = activation.Code.Iterators - 1; index >= from; index--)
        {
            object? open = machine.Iterators[activation.Iterators + index];
            machine.Iterators[activation.Iterators + index] = null;
            switch (open)
            {
                case IScriptStream stream:
                    await stream.Close();
                    break;
                case IDisposable enumerator:
                    enumerator.Dispose();
                    break;
            }
        }
    }

    // Gives a script error its trace, closes what was open and passes the exception on.
    private async ValueTask<Slot> Unwind(Machine machine, Exception exception)
    {
        if (exception is ScriptException error)
        {
            if (machine.Depth > 0)
            {
                FillTrace(error.Error, Materialize(machine));
            }

            exception = new ScriptException(error.Error);
        }

        await Abandon(machine);
        Release(machine);
        ExceptionDispatchInfo.Throw(exception);
        return Slot.Null;
    }

    private void Restore(ExecutionFrame? previous)
    {
        if (!ReferenceEquals(callStack.Current, previous))
        {
            callStack.Current = previous;
        }
    }

    private void Release(Machine machine)
    {
        machine.Reset();
        if (Interlocked.CompareExchange(ref spare, machine, null) is not null)
        {
            machines.Add(machine);
        }
    }

    // Closes what an error left open, innermost first.
    private async ValueTask Abandon(Machine machine)
    {
        while (machine.Depth > 0)
        {
            await CloseIterators(machine, machine.Top, 0);
            machine.Pop();
        }
    }

    private Activation Start(Machine machine, ScriptFunction function, CompiledBody code, int result)
    {
        int depth = (machine.Caller?.Depth ?? 0) + machine.Depth + 1;
        if (depth > MaximumCallDepth)
        {
            throw ScriptException.StackError($"The call depth limit of {MaximumCallDepth} was exceeded in {function.Name}");
        }

        // Only a new run uses the native stack: a call from one compiled body to another stays in the same loop.
        if (result < 0 && !RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw ScriptException.StackError($"The native stack is exhausted at call depth {depth} in {function.Name}");
        }

        ScriptType? returnType = function.ReturnType;
        if (machine.Depth > 0 && machine.Top.Frame is { } caller)
        {
            caller.Current = machine.Top.Span;
        }

        Activation activation = machine.Push(function, code);
        activation.Result = result;
        activation.ReturnType = returnType;
        activation.Scope = code.NeedsScope ? function.Scope.CreateChild() : function.Scope;
        return activation;
    }

    // Makes the frames that built-ins, errors and the interpreter need; calls between compiled functions do without them.
    private ExecutionFrame Materialize(Machine machine)
    {
        int first = machine.Depth - 1;
        while (first >= 0 && machine.At(first).Frame is null)
        {
            first--;
        }

        for (int depth = first + 1; depth < machine.Depth; depth++)
        {
            Activation activation = machine.At(depth);
            activation.Frame = new ExecutionFrame(activation.Function.Name, depth == 0 ? machine.Caller : machine.At(depth - 1).Frame, activation.ReturnType, machine.Cancellation) { Current = activation.Span };
        }

        ExecutionFrame frame = machine.Top.Frame!;
        if (!machine.IsInterpreting)
        {
            frame.Current = machine.Top.Span;
        }

        return frame;
    }

    private ExecutionFrame Reveal(Machine machine)
    {
        ExecutionFrame frame = Materialize(machine);

        // Setting an ambient value costs an allocation, and it is usually this one already.
        if (!ReferenceEquals(callStack.Current, frame))
        {
            callStack.Current = frame;
        }

        return frame;
    }

    private CallArguments Arguments(CallSite site, Slot[] registers, int first)
    {
        if (site.Names is null)
        {
            if (site.Count == 0)
            {
                return CallArguments.Empty;
            }

            return new CallArguments { PositionalSlots = registers.AsSpan(first, site.Count).ToArray() };
        }

        List<Slot> positional = new(site.Count);
        List<KeyValuePair<string, Slot>> named = [];
        for (int index = 0; index < site.Count; index++)
        {
            if (site.Names?[index] is string name)
            {
                named.Add(new(name, registers[first + index]));
            }
            else
            {
                positional.Add(registers[first + index]);
            }
        }

        return new CallArguments { PositionalSlots = [.. positional], NamedSlots = [.. named] };
    }

    private BuiltinProperty? FindProperty(MemberSite site, string owner, bool isStatic)
    {
        if (site.Property is { } known && known.IsStatic == isStatic && known.Owner == owner)
        {
            return known;
        }

        BuiltinProperty? found = isStatic ? registry.FindProperty(owner, site.Name) : registry.FindInstanceProperty(owner, site.Name);
        if (found is not null)
        {
            site.Property = found;
        }

        return found;
    }

    private int FieldIndex(MemberSite site, RecordType type)
    {
        if (site.Field is { } known && ReferenceEquals(known.Type, type))
        {
            return known.Index;
        }

        int index = type.IndexOf(site.Name);
        if (index >= 0)
        {
            site.Field = new(type, index);
        }

        return index;
    }

    private bool IsMapEntry(MemberSite site)
    {
        if (site.OnMap == MapMember.Unknown)
        {
            site.OnMap = registry.FindInstanceProperty("Map", site.Name) is null && registry.FindMethod("Map", site.Name) is null ? MapMember.Entry : MapMember.BuiltIn;
        }

        return site.OnMap == MapMember.Entry;
    }

    private bool TryGetProperty(Slot target, MemberSite site, out Slot value)
    {
        value = default;
        switch (target.Reference)
        {
            case NamespaceValue space:
                if (FindProperty(site, space.Name, true)?.SlotGetter is { } constant)
                {
                    value = constant(null);
                    return true;
                }

                return false;
            case ScriptValue instance and not (RecordValue or TypeValue or ErrorValue or EnumerationMember):
                if (FindProperty(site, instance.TypeName, false)?.SlotGetter is { } getter)
                {
                    value = getter(instance);
                    return true;
                }

                return false;
            default:
                return false;
        }
    }

    private int ParameterIndex(IReadOnlyList<ScriptParameter> parameters, string name)
    {
        for (int index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Name == name)
            {
                return index;
            }
        }

        return -1;
    }

    private bool MatchesNames(ScriptFunction function, CallSite site)
    {
        IReadOnlyList<ScriptParameter> parameters = function.Parameters;
        ulong filled = 0;
        int position = 0;
        for (int index = 0; index < site.Count; index++)
        {
            int parameter = site.Names![index] is string name ? ParameterIndex(parameters, name) : position++;
            if (parameter < 0 || parameter >= parameters.Count || (filled & (1UL << parameter)) != 0)
            {
                return false;
            }

            filled |= 1UL << parameter;
        }

        for (int index = 0; index < parameters.Count; index++)
        {
            if ((filled & (1UL << index)) == 0 && parameters[index].Default is null)
            {
                return false;
            }
        }

        return true;
    }

    private bool IsInlinable(ScriptFunction function)
        => ReferenceEquals(function.Runner, this) && function.Stub is null && !function.IsExclusive && !function.IsQueued && (function.DebounceDelay is null || function.Policies is null) && Code(function) is not null;

    private void Enter(Machine machine, ScriptFunction function, CallSite site, int first, int result)
    {
        CompiledBody code = function.Code!;
        IReadOnlyList<ScriptParameter> parameters = function.Parameters;
        if (site.Names is null && site.Count <= parameters.Count && function.RestIndex < 0 && site.Count >= function.RequiredArgumentCount)
        {
            Activation direct = Start(machine, function, code, result);
            Slot[] registers = machine.Registers;
            for (int index = 0; index < site.Count; index++)
            {
                registers[direct.Registers + index] = registers[first + index];
            }

            return;
        }

        if (site.Names is not null && function.RestIndex < 0 && parameters.Count <= 64 && MatchesNames(function, site))
        {
            Activation named = Start(machine, function, code, result);
            int position = 0;
            for (int index = 0; index < site.Count; index++)
            {
                int parameter = site.Names[index] is string name ? ParameterIndex(parameters, name) : position++;
                machine.Registers[named.Registers + parameter] = machine.Registers[first + index];
            }

            return;
        }

        Slot[] values = function.BindSlots(Arguments(site, machine.Registers, first));
        Activation activation = Start(machine, function, code, result);
        values.CopyTo(machine.Registers, activation.Registers);
    }

    private bool Invoke(Machine machine, ValueTask<ScriptValue> task, int target)
    {
        if (task.IsCompleted)
        {
            machine.Registers[target] = Slot.From(task.GetAwaiter().GetResult());
            return true;
        }

        machine.Target = target;
        machine.PendingValue = task;
        return false;
    }

    private bool TryCallDirect(Machine machine, BuiltinFunction? function, ScriptValue? receiver, CallSite site, int first, int target, out bool completed)
    {
        completed = true;
        if (function is null || function.Stub is not null || (function.Direct is null && function.DirectTask is null))
        {
            return false;
        }

        ThrowIfCancelled(machine);
        Reveal(machine);
        if (function.IsTransient && site.Names is null && function.Direct is { } transient)
        {
            BoundArguments shared = machine.Arguments ??= new BoundArguments(function, null, [], 0, []);
            function.Rebind(shared, receiver, machine.Registers.AsSpan(first, site.Count));
            Slot answer = transient(shared);
            shared.Release();
            machine.Registers[target] = answer.IsEmpty ? Slot.Null : answer;
            return true;
        }

        BoundArguments bound = site.Names is null ? function.Bind(receiver, machine.Registers.AsSpan(first, site.Count)) : function.Bind(receiver, Arguments(site, machine.Registers, first));
        if (function.Direct is { } direct)
        {
            Slot result = direct(bound);
            machine.Registers[target] = result.IsEmpty ? Slot.Null : result;
            return true;
        }

        ValueTask<Slot> task = function.DirectTask!(bound, machine.Cancellation);
        if (task.IsCompleted)
        {
            Slot result = task.GetAwaiter().GetResult();
            machine.Registers[target] = result.IsEmpty ? Slot.Null : result;
            return true;
        }

        machine.Target = target;
        machine.PendingValue = Boxed(task);
        completed = false;
        return true;
    }

    // The built-in a method call reaches, remembered at the call site for the next receiver of the same kind.
    private BuiltinFunction? FindBuiltin(CallSite site, ScriptValue receiver)
    {
        bool isMethod = receiver is not NamespaceValue;
        string owner = receiver switch
        {
            NamespaceValue space => space.Name,
            RecordValue => "Record",
            EnumerationMember => "EnumerationMember",
            _ => receiver.TypeName,
        };
        if (site.Builtin is { } known && known.IsMethod == isMethod && known.Owner == owner)
        {
            return known;
        }

        BuiltinFunction? found = isMethod ? operations.FindMethod(receiver, site.Name) : registry.FindFunction(owner, site.Name);
        if (found is not null)
        {
            site.Builtin = found;
        }

        return found;
    }

    private bool CallValue(Machine machine, ScriptValue callee, CallSite site, int first, int target)
    {
        if (callee is FunctionValue { Callable: BuiltinCallable builtin } && TryCallDirect(machine, builtin.Function, builtin.Receiver, site, first, target, out bool done))
        {
            return done;
        }

        ThrowIfCancelled(machine);
        if (callee is FunctionValue { Callable: ScriptFunction function } && IsInlinable(function))
        {
            Enter(machine, function, site, first, target);
            return true;
        }

        if (callee is RecordType complete && site.Names is null && site.Count == complete.Fields.Count)
        {
            Reveal(machine);
            machine.Registers[target] = Slot.FromReference(complete.Create(machine.Registers.AsSpan(first, site.Count)));
            return true;
        }

        CallArguments arguments = Arguments(site, machine.Registers, first);
        Reveal(machine);
        return Invoke(
            machine,
            callee is RecordType record ? CreateRecord(record, arguments, machine.Cancellation) : ResolveValue(callee, site.Name).Invoke(arguments, machine.Cancellation),
            target);
    }

    private bool CallBound(Machine machine, ScriptValue callee, string name, CallArguments arguments, int target)
    {
        ThrowIfCancelled(machine);
        if (callee is FunctionValue { Callable: ScriptFunction function } && IsInlinable(function))
        {
            Slot[] values = function.BindSlots(arguments);
            Activation activation = Start(machine, function, function.Code!, target);
            values.CopyTo(machine.Registers, activation.Registers);

            return true;
        }

        Reveal(machine);
        return Invoke(machine, callee is RecordType record ? CreateRecord(record, arguments, machine.Cancellation) : ResolveValue(callee, name).Invoke(arguments, machine.Cancellation), target);
    }

    private ValueTask<ScriptValue> CallReceiver(Machine machine, ScriptValue receiver, string name, CallArguments arguments)
        => receiver is NamespaceValue space
            ? registry.FindFunction(space.Name, name)!.Invoke(null, arguments, machine.Cancellation)
            : operations.FindMethod(receiver, name) is { } method ? method.Invoke(receiver, arguments, machine.Cancellation) : operations.CallMethod(receiver, name, arguments, machine.Cancellation);

    private bool IsNamespaceFunction(string owner, string name)
        => registry.FindProperty(owner, name) is null && registry.FindFunction(owner, name) is not null;

    // Step is too large for the runtime to inline helpers into it by itself. These three measured faster when forced, and forcing the comparisons too measured slower.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void ThrowIfCancelled(Machine machine)
    {
        if (machine.Cancellation.IsCancellationRequested)
        {
            throw ScriptException.CancelledError("The task was cancelled");
        }

        if (interrupted.IsRaised)
        {
            throw Interrupted();
        }
    }

    private void RequireCallable(ScriptValue value, string name)
    {
        if (value is not (FunctionValue or RecordType))
        {
            throw ScriptException.TypeError($"'{name}' is not callable, it is a {value.TypeName}");
        }
    }

    // Goes on after interpreted syntax: at the next instruction, or where return, break or continue lead.
    private void Follow(Machine machine, Flow flow)
    {
        Activation activation = machine.Top;
        Instruction instruction = activation.Code.Instructions[activation.Next - 1];
        FlowSite site = (FlowSite)instruction.Operand!;
        if (flow.Value is not null)
        {
            machine.Registers[activation.Registers + instruction.A] = Slot.From(flow.Value);
        }

        int next = flow.Kind switch
        {
            FlowKind.Return => site.Return,
            FlowKind.Break => site.Break,
            FlowKind.Continue => site.Continue,
            _ => activation.Next,
        };
        activation.Next = next >= 0 ? next : throw new FlowSignalException(flow);
    }

    private void Take(Machine machine, ScriptValue? item)
    {
        Activation activation = machine.Top;
        if (item is null)
        {
            activation.Next = activation.Code.Instructions[activation.Next - 1].C;
            return;
        }

        machine.Registers[machine.Target] = Slot.From(item);
    }

    // The scopes of enclosing functions are small and searched every time. From the module scope out, what a name means only changes when one of those scopes declares something.
    private Variable Locate(NameSite site, IScriptScope scope)
    {
        IScriptScope outer = scope;
        while (outer.Parent is { Parent: not null } parent)
        {
            if (outer.FindLocal(site.Name) is { } near)
            {
                return near;
            }

            outer = parent;
        }

        int stamp = outer.Version + (outer.Parent?.Version ?? 0);
        if (site.Cache is { } known && ReferenceEquals(known.Scope, outer) && known.Stamp == stamp)
        {
            return known.Variable;
        }

        Variable found = outer.Find(site.Name) ?? throw (site.IsImplicit
            ? ScriptException.ReferenceError("'_' is only valid as an argument of a call")
            : ScriptException.ReferenceError($"Unknown name '{site.Name}'.{site.Locals.Concat(scope.VisibleNames).DidYouMean(site.Name)}"));
        site.Cache = new(outer, stamp, found);
        return found;
    }

    // An end that is not an integer goes through the range itself, which raises the same error as when the range is made and walked.
    private void StartCount(Span<Slot> r, in Instruction instruction)
    {
        Slot start = r[instruction.B];
        Slot end = r[instruction.C];
        bool isInclusive = (bool)instruction.Operand!;
        long first = start.Integer;
        long count = 0;
        if (start.IsInteger && end.IsInteger)
        {
            count = RangeValue.Count(first, end.Integer, isInclusive);
        }
        else
        {
            operations.Iterate(operations.MakeRange(start.Value!, end.Value!, isInclusive)).GetEnumerator().MoveNext();
        }

        r[instruction.A] = Slot.FromInteger(first);
        r[instruction.A + 1] = Slot.FromInteger(count);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Slot Add(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            long sum = unchecked(left.Integer + right.Integer);
            if (((left.Integer ^ sum) & (right.Integer ^ sum)) >= 0)
            {
                return Slot.FromInteger(sum);
            }
        }
        else if (Numbers(left, right, out double first, out double second))
        {
            return Slot.FromNumber(first + second);
        }

        return Slot.From(operations.Add(left.Value!, right.Value!));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Slot Subtract(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            long difference = unchecked(left.Integer - right.Integer);
            if (((left.Integer ^ right.Integer) & (left.Integer ^ difference)) >= 0)
            {
                return Slot.FromInteger(difference);
            }
        }
        else if (Numbers(left, right, out double first, out double second))
        {
            return Slot.FromNumber(first - second);
        }

        return Slot.From(operations.Subtract(left.Value!, right.Value!));
    }

    private Slot Multiply(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            long high = Math.BigMul(left.Integer, right.Integer, out long low);
            if (high == (low >> 63))
            {
                return Slot.FromInteger(low);
            }
        }
        else if (Numbers(left, right, out double first, out double second))
        {
            return Slot.FromNumber(first * second);
        }

        return Slot.From(operations.Multiply(left.Value!, right.Value!));
    }

    private Slot Divide(Slot left, Slot right)
        => Numbers(left, right, out double first, out double second) && second != 0 ? Slot.FromNumber(first / second) : Slot.From(operations.Divide(left.Value!, right.Value!));

    private Slot Remainder(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger && right.Integer > 0)
        {
            long remainder = left.Integer % right.Integer;
            return Slot.FromInteger(remainder < 0 ? remainder + right.Integer : remainder);
        }

        return Slot.From(operations.Remainder(left.Value!, right.Value!));
    }

    private Slot Negate(Slot value)
    {
        if (value.IsInteger && value.Integer != long.MinValue)
        {
            return Slot.FromInteger(-value.Integer);
        }

        return value.IsNumber ? Slot.FromNumber(-value.Number) : Slot.From(operations.Negate(value.Value!));
    }

    private bool Less(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            return left.Integer < right.Integer;
        }

        return Numbers(left, right, out double first, out double second) ? first < second : operations.Less(left.Value!, right.Value!);
    }

    private bool LessOrEqual(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            return left.Integer <= right.Integer;
        }

        return Numbers(left, right, out double first, out double second) ? first <= second : operations.LessOrEqual(left.Value!, right.Value!);
    }

    private bool Greater(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            return left.Integer > right.Integer;
        }

        return Numbers(left, right, out double first, out double second) ? first > second : operations.Greater(left.Value!, right.Value!);
    }

    private bool GreaterOrEqual(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            return left.Integer >= right.Integer;
        }

        return Numbers(left, right, out double first, out double second) ? first >= second : operations.GreaterOrEqual(left.Value!, right.Value!);
    }

    private bool Equal(Slot left, Slot right)
    {
        if (left.IsInteger && right.IsInteger)
        {
            return left.Integer == right.Integer;
        }

        if (left.IsNumber && right.IsNumber)
        {
            return left.Number == right.Number;
        }

        if (left.IsCondition && right.IsCondition)
        {
            return left.Condition == right.Condition;
        }

        return operations.Equal(left.Value!, right.Value!);
    }

    private bool Truth(Slot value)
        => value.IsCondition ? value.Condition : operations.IsTrue(value.Value!);

    // True when both are integers or numbers and at least one is a number, which is when a calculation or a comparison is done on doubles.
    private bool Numbers(Slot left, Slot right, out double first, out double second)
    {
        first = 0;
        second = 0;
        if (left.IsNumber)
        {
            first = left.Number;
        }
        else if (left.IsInteger)
        {
            first = left.Integer;
        }
        else
        {
            return false;
        }

        if (right.IsNumber)
        {
            second = right.Number;
            return true;
        }

        if (right.IsInteger)
        {
            second = right.Integer;
            return left.IsNumber;
        }

        return false;
    }

    private Slot TextOf(Slot value)
        => value.Reference is TextValue text
            ? Slot.FromReference(text)
            : Slot.FromReference(new TextValue(value.IsInteger ? value.Integer.ToString(CultureInfo.InvariantCulture) : value.IsNumber ? NumberValue.Format(value.Number) : value.IsCondition ? (value.Condition ? "true" : "false") : value.Value!.ToText()));

    private Slot Coerce(ScriptType type, Slot value, CoercionKind kind, string name, string function)
        => type.TryCoerce(value, out Slot result) ? result : Slot.From(CoerceLazily(type, value.IsEmpty ? NullValue.Instance : value.Value!, kind, name, function));

    // The text of a failure is made only when there is one, because a call checks its parameters and result every time.
    private ScriptValue CoerceLazily(ScriptType type, ScriptValue value, CoercionKind kind, string name, string function)
    {
        try
        {
            return type.Coerce(value);
        }
        catch (ScriptException exception) when (kind != CoercionKind.Assignment && exception.Error.Kind.Name == "TypeError")
        {
            string context = kind switch
            {
                CoercionKind.Parameter => $"Parameter '{name}' of {function}",
                CoercionKind.Result => $"The result of {function}",
                _ => name.Length == 0 ? "Annotation of the declaration" : $"Annotation of '{name}'",
            };
            throw ScriptException.TypeError($"{context}: {exception.Message}");
        }
    }

    // Runs instructions until the outermost call returns or something has to be waited for. It is optimized from the start,
    // because it can be entered once and loop for the life of a script, which tiered compilation would never revisit.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private Pause Step(Machine machine)
    {
        while (true)
        {
            Activation activation = machine.Top;
            Instruction[] instructions = activation.Code.Instructions;
            int depth = machine.Depth;
            Span<Slot> r = machine.Registers.AsSpan(activation.Registers, activation.Code.Registers);

            // This inner loop runs one call; a call that starts or ends jumps out of it, because that moves the registers.
            while (true)
            {
                ref readonly Instruction instruction = ref instructions[activation.Next++];
                switch (instruction.Code)
                {
                    case OpCode.Constant:
                        r[instruction.A] = (Slot)instruction.Operand!;
                        break;
                    case OpCode.Null:
                        r[instruction.A] = Slot.Null;
                        break;
                    case OpCode.Move:
                        r[instruction.A] = r[instruction.B];
                        break;
                    case OpCode.LoadCell:
                        r[instruction.A] = machine.Cells[activation.Cells + instruction.B]!.ReadSlot();
                        break;
                    case OpCode.StoreCell:
                        machine.Cells[activation.Cells + instruction.B]!.Assign(r[instruction.A]);
                        break;
                    case OpCode.DeclareCell:
                        {
                            CompiledLocal local = (CompiledLocal)instruction.Operand!;
                            ScriptType? declared = local.Type is null ? null : ResolveType(local.Type, activation.Scope);
                            Variable? forward = activation.Scope.FindLocal(local.Name);
                            if (forward is { IsInitialized: false } && forward.Kind == local.Kind)
                            {
                                forward.Type = declared;
                                forward.Initialize(r[instruction.A]);
                                machine.Cells[activation.Cells + instruction.B] = forward;
                                break;
                            }

                            Variable variable = new(local.Name, local.Kind, declared) { IsPrivate = local.IsPrivate };
                            variable.Initialize(r[instruction.A]);
                            machine.Cells[activation.Cells + instruction.B] = activation.Scope.Add(variable);
                            break;
                        }

                    case OpCode.LoadName:
                        r[instruction.A] = Locate((NameSite)instruction.Operand!, activation.Function.Scope).ReadSlot();
                        break;
                    case OpCode.FindName:
                        machine.Cells[activation.Cells + instruction.B] = Locate((NameSite)instruction.Operand!, activation.Function.Scope);
                        break;
                    case OpCode.CoerceDeclared:
                        {
                            VariableDeclarationSyntax declaration = (VariableDeclarationSyntax)instruction.Operand!;
                            r[instruction.A] = Coerce(ResolveType(declaration.Type!, activation.Scope), r[instruction.A], CoercionKind.Declaration, declaration.Pattern is BindingPatternSyntax binding ? binding.Name : string.Empty, activation.Function.Name);
                            break;
                        }

                    case OpCode.CoerceAssigned:
                        r[instruction.A] = Coerce(ResolveType((TypeSyntax)instruction.Operand!, activation.Scope), r[instruction.A], CoercionKind.Assignment, string.Empty, string.Empty);
                        break;
                    case OpCode.CoerceParameter:
                        {
                            ScriptParameter parameter = activation.Function.Parameters[instruction.B];
                            if (parameter.Type is not null)
                            {
                                r[instruction.A] = Coerce(parameter.Type, r[instruction.A].IsEmpty ? Slot.Null : r[instruction.A], CoercionKind.Parameter, parameter.Name, activation.Function.Name);
                            }

                            break;
                        }

                    case OpCode.Add:
                        r[instruction.A] = Add(r[instruction.B], r[instruction.C]);
                        break;
                    case OpCode.Subtract:
                        r[instruction.A] = Subtract(r[instruction.B], r[instruction.C]);
                        break;
                    case OpCode.AddInteger:
                        r[instruction.A] = Add(r[instruction.B], Slot.FromInteger(instruction.C));
                        break;
                    case OpCode.SubtractInteger:
                        r[instruction.A] = Subtract(r[instruction.B], Slot.FromInteger(instruction.C));
                        break;
                    case OpCode.Multiply:
                        r[instruction.A] = Multiply(r[instruction.B], r[instruction.C]);
                        break;
                    case OpCode.Divide:
                        r[instruction.A] = Divide(r[instruction.B], r[instruction.C]);
                        break;
                    case OpCode.Remainder:
                        r[instruction.A] = Remainder(r[instruction.B], r[instruction.C]);
                        break;
                    case OpCode.Power:
                        r[instruction.A] = Slot.From(operations.Power(r[instruction.B].Value!, r[instruction.C].Value!));
                        break;
                    case OpCode.Less:
                        r[instruction.A] = Slot.FromCondition(Less(r[instruction.B], r[instruction.C]));
                        break;
                    case OpCode.LessOrEqual:
                        r[instruction.A] = Slot.FromCondition(LessOrEqual(r[instruction.B], r[instruction.C]));
                        break;
                    case OpCode.Greater:
                        r[instruction.A] = Slot.FromCondition(Greater(r[instruction.B], r[instruction.C]));
                        break;
                    case OpCode.GreaterOrEqual:
                        r[instruction.A] = Slot.FromCondition(GreaterOrEqual(r[instruction.B], r[instruction.C]));
                        break;
                    case OpCode.Equal:
                        r[instruction.A] = Slot.FromCondition(Equal(r[instruction.B], r[instruction.C]));
                        break;
                    case OpCode.NotEqual:
                        r[instruction.A] = Slot.FromCondition(!Equal(r[instruction.B], r[instruction.C]));
                        break;
                    case OpCode.In:
                        r[instruction.A] = Slot.FromCondition(operations.Contains(r[instruction.B].Value!, r[instruction.C].Value!));
                        break;
                    case OpCode.Negate:
                        r[instruction.A] = Negate(r[instruction.B]);
                        break;
                    case OpCode.Not:
                        r[instruction.A] = Slot.FromCondition(!Truth(r[instruction.B]));
                        break;
                    case OpCode.Truth:
                        r[instruction.A] = Slot.FromCondition(Truth(r[instruction.B]));
                        break;
                    case OpCode.Jump:
                        activation.Next = instruction.A;
                        break;
                    case OpCode.JumpIfFalse:
                        if (!Truth(r[instruction.B]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpUnlessLess:
                        if (!Less(r[instruction.B], r[instruction.C]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpUnlessLessOrEqual:
                        if (!LessOrEqual(r[instruction.B], r[instruction.C]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpUnlessGreater:
                        if (!Greater(r[instruction.B], r[instruction.C]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpUnlessGreaterOrEqual:
                        if (!GreaterOrEqual(r[instruction.B], r[instruction.C]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpUnlessEqual:
                        if (!Equal(r[instruction.B], r[instruction.C]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpUnlessNotEqual:
                        if (Equal(r[instruction.B], r[instruction.C]))
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpIfNull:
                        if (r[instruction.B].IsNull)
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpIfFilled:
                        if (!r[instruction.B].IsEmpty)
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.JumpIfNotNull:
                        if (!r[instruction.B].IsNull)
                        {
                            activation.Next = instruction.A;
                        }

                        break;
                    case OpCode.Text:
                        r[instruction.A] = TextOf(r[instruction.B]);
                        break;
                    case OpCode.Interpolate:
                        {
                            StringBuilder builder = new();
                            string?[] parts = (string?[])instruction.Operand!;
                            int register = instruction.B;
                            foreach (string? part in parts)
                            {
                                builder.Append(part ?? ((TextValue)r[register++].Reference!).Text);
                            }

                            r[instruction.A] = Slot.FromReference(new TextValue(builder.ToString()));
                            break;
                        }

                    case OpCode.NewList:
                        r[instruction.A] = Slot.FromReference(new ListValue());
                        break;
                    case OpCode.ListAdd:
                        ((ListValue)r[instruction.A].Reference!).Items.AddSlot(r[instruction.B]);
                        break;
                    case OpCode.Range:
                        if (instruction.B >= 0 && instruction.C >= 0 && r[instruction.B].IsInteger && r[instruction.C].IsInteger)
                        {
                            r[instruction.A] = Slot.FromReference(new RangeValue(r[instruction.B].Integer, r[instruction.C].Integer, (bool)instruction.Operand!));
                            break;
                        }

                        r[instruction.A] = Slot.FromReference(operations.MakeRange(instruction.B < 0 ? NullValue.Instance : r[instruction.B].Value!, instruction.C < 0 ? NullValue.Instance : r[instruction.C].Value!, (bool)instruction.Operand!));
                        break;
                    case OpCode.IsType:
                        r[instruction.A] = Slot.FromCondition(operations.IsType(r[instruction.B].Value!, ResolveType((TypeSyntax)instruction.Operand!, activation.Scope)));
                        break;
                    case OpCode.GetMember:
                        {
                            MemberSite site = (MemberSite)instruction.Operand!;
                            if (site.IsLength)
                            {
                                if (r[instruction.B].Reference is ListValue counted)
                                {
                                    r[instruction.A] = Slot.FromInteger(counted.Count);
                                    break;
                                }

                                if (r[instruction.B].Reference is TextValue measured)
                                {
                                    r[instruction.A] = Slot.FromInteger(measured.Length);
                                    break;
                                }
                            }

                            if (r[instruction.B].Reference is RecordValue fielded && FieldIndex(site, fielded.Type) is int field and >= 0)
                            {
                                r[instruction.A] = fielded.GetSlotAt(field);
                                break;
                            }

                            if (TryGetProperty(r[instruction.B], site, out Slot property))
                            {
                                r[instruction.A] = property;
                                break;
                            }

                            if (r[instruction.B].Reference is MapValue keyed && IsMapEntry(site))
                            {
                                r[instruction.A] = keyed.GetSlot(site.Name);
                                break;
                            }

                            r[instruction.A] = Slot.From(operations.GetMember(r[instruction.B].Value!, site.Name));
                            break;
                        }

                    case OpCode.SetMember:
                        {
                            MemberSite site = (MemberSite)instruction.Operand!;
                            if (r[instruction.B].Reference is RecordValue fielded && FieldIndex(site, fielded.Type) is int field and >= 0)
                            {
                                fielded.SetSlotAt(field, r[instruction.C]);
                                break;
                            }

                            if (r[instruction.B].Reference is MapValue mapped)
                            {
                                mapped.SetSlot(site.Name, r[instruction.C]);
                                break;
                            }

                            operations.SetMember(r[instruction.B].Value!, site.Name, r[instruction.C].Value!);
                            break;
                        }

                    case OpCode.GetIndex:
                        if (r[instruction.B].Reference is ListValue indexed && r[instruction.C].IsInteger)
                        {
                            long position = r[instruction.C].Integer;
                            position = position < 0 ? position + indexed.Count : position;
                            if ((ulong)position < (ulong)indexed.Count)
                            {
                                r[instruction.A] = indexed.GetSlot((int)position);
                                break;
                            }
                        }

                        if (r[instruction.C].Reference is TextValue lookup)
                        {
                            if (r[instruction.B].Reference is MapValue looked)
                            {
                                r[instruction.A] = looked.GetSlot(lookup.Text);
                                break;
                            }

                            if (r[instruction.B].Reference is RecordValue read && read.Type.IndexOf(lookup.Text) is int column and >= 0)
                            {
                                r[instruction.A] = read.GetSlotAt(column);
                                break;
                            }
                        }

                        r[instruction.A] = Slot.From(operations.Index(r[instruction.B].Value!, r[instruction.C].Value!));
                        break;
                    case OpCode.SetIndex:
                        if (r[instruction.A].Reference is ListValue assigned && r[instruction.B].IsInteger)
                        {
                            long position = r[instruction.B].Integer;
                            position = position < 0 ? position + assigned.Count : position;
                            if ((ulong)position < (ulong)assigned.Count)
                            {
                                assigned.SetSlot((int)position, r[instruction.C]);
                                break;
                            }
                        }

                        if (r[instruction.B].Reference is TextValue key)
                        {
                            if (r[instruction.A].Reference is MapValue stored)
                            {
                                stored.SetSlot(key.Text, r[instruction.C]);
                                break;
                            }

                            if (r[instruction.A].Reference is RecordValue written && written.Type.IndexOf(key.Text) is int slot and >= 0)
                            {
                                written.SetSlotAt(slot, r[instruction.C]);
                                break;
                            }
                        }

                        operations.SetIndex(r[instruction.A].Value!, r[instruction.B].Value!, r[instruction.C].Value!);
                        break;
                    case OpCode.Lambda:
                        {
                            LambdaSite site = (LambdaSite)instruction.Operand!;
                            r[instruction.A] = Slot.FromReference(new FunctionValue(new ScriptFunction("lambda", site.Lambda.Parameters, null, site.Lambda.Body, null, activation.Scope, this, types, site.Lambda.Span) { Layout = site.Layout }));
                            break;
                        }

                    case OpCode.TypedLambda:
                        {
                            LambdaSite site = (LambdaSite)instruction.Operand!;
                            ScriptType? expected = Expected(site.Expected!, machine, activation, r);
                            r[instruction.A] = Slot.FromReference(new FunctionValue(new ScriptFunction("lambda", site.Lambda.Parameters, null, site.Lambda.Body, null, activation.Scope, this, types, site.Lambda.Span) { ExpectedResult = expected?.CallbackSignature?.ReturnType, Layout = site.Layout }));
                            break;
                        }

                    case OpCode.Shorthand:
                        {
                            ShorthandSite site = (ShorthandSite)instruction.Operand!;
                            r[instruction.A] = Slot.From(ResolveShorthand(Expected(site.Expected, machine, activation, r), site.Name));
                            break;
                        }

                    case OpCode.ImplicitLambda:
                        {
                            ExpressionSyntax body = (ExpressionSyntax)instruction.Operand!;
                            if (activation.Scope.Find("_") is null || !implicits.ReachesBare(body))
                            {
                                r[instruction.A] = Slot.From(ImplicitLambda(body, activation.Scope));
                                break;
                            }

                            ExecutionFrame frame = Reveal(machine);
                            machine.IsInterpreting = true;
                            if (!Invoke(machine, Eval(body, activation.Scope, frame), activation.Registers + instruction.A))
                            {
                                return Pause.Value;
                            }

                            machine.IsInterpreting = false;
                            break;
                        }

                    case OpCode.Function:
                        {
                            FunctionDeclarationSyntax declaration = (FunctionDeclarationSyntax)instruction.Operand!;
                            Reveal(machine);
                            Variable variable = new(declaration.Name, VariableKind.Definition);
                            variable.Initialize(new FunctionValue(CreateFunction(declaration, activation.Scope)));
                            machine.Cells[activation.Cells + instruction.A] = activation.Scope.Add(variable);
                            break;
                        }

                    case OpCode.CheckCallable:
                        RequireCallable(r[instruction.B].Value!, (string)instruction.Operand!);
                        break;
                    case OpCode.PrepareMethod:
                        {
                            CallSite site = (CallSite)instruction.Operand!;
                            if (r[instruction.B].Reference is TypeValue type && !(type is NamespaceValue && (site.Builtin is { IsMethod: false } known && known.Owner == type.Name || IsNamespaceFunction(type.Name, site.Name))))
                            {
                                ScriptValue member = operations.GetMember(type, site.Name);
                                RequireCallable(member, $"{type.Name}.{site.Name}");
                                r[instruction.A] = Slot.From(member);
                            }
                            else
                            {
                                r[instruction.A] = Slot.Empty;
                            }

                            break;
                        }

                    case OpCode.Call:
                        if (!CallValue(machine, r[instruction.B].Value!, (CallSite)instruction.Operand!, activation.Registers + instruction.C, activation.Registers + instruction.A))
                        {
                            return Pause.Value;
                        }

                        if (machine.Depth != depth)
                        {
                            goto Moved;
                        }

                        break;
                    case OpCode.CallMethod:
                        {
                            CallSite site = (CallSite)instruction.Operand!;
                            if (r[site.Member].Reference is ScriptValue member)
                            {
                                if (!CallValue(machine, member, site, activation.Registers + instruction.C, activation.Registers + instruction.A))
                                {
                                    return Pause.Value;
                                }

                                if (machine.Depth != depth)
                                {
                                    goto Moved;
                                }

                                break;
                            }

                            if (site.Count == 1 && site.Names is null && site.Name is "Add" && r[instruction.B].Reference is ListValue appended)
                            {
                                ThrowIfCancelled(machine);
                                appended.AddSlot(r[instruction.C]);
                                r[instruction.A] = Slot.Null;
                                break;
                            }

                            ScriptValue receiver = r[instruction.B].Value!;
                            if (TryCallDirect(machine, FindBuiltin(site, receiver), receiver is NamespaceValue ? null : receiver, site, activation.Registers + instruction.C, activation.Registers + instruction.A, out bool finished))
                            {
                                if (!finished)
                                {
                                    return Pause.Value;
                                }

                                break;
                            }

                            CallArguments arguments = Arguments(site, machine.Registers, activation.Registers + instruction.C);
                            ThrowIfCancelled(machine);
                            Reveal(machine);
                            if (!Invoke(machine, CallReceiver(machine, receiver, site.Name, arguments), activation.Registers + instruction.A))
                            {
                                return Pause.Value;
                            }

                            break;
                        }

                    case OpCode.Return:
                        {
                            Slot result = r[instruction.A].IsEmpty ? Slot.Null : r[instruction.A];
                            if (activation.ReturnType is { } returnType)
                            {
                                result = Coerce(returnType, result, CoercionKind.Result, string.Empty, activation.Function.Name);
                            }

                            int target = activation.Result;
                            machine.Pop();
                            if (machine.Depth == 0)
                            {
                                machine.Result = result;
                                return Pause.Done;
                            }

                            machine.Registers[target] = result;
                            goto Moved;
                        }

                    case OpCode.EnterScope:
                        activation.Scope = activation.Scope.CreateChild();
                        break;
                    case OpCode.LeaveScope:
                        for (int level = 0; level < instruction.A; level++)
                        {
                            activation.Scope = activation.Scope.Parent!;
                        }

                        break;
                    case OpCode.CheckCancellation:
                        ThrowIfCancelled(machine);
                        break;
                    case OpCode.Iterate:
                        machine.Iterators[activation.Iterators + instruction.A] = r[instruction.B].Reference switch
                        {
                            IScriptStream stream => stream,
                            ListValue list => new ListCursor(list),
                            RangeValue { IsClosed: true, Step: not 0 } range => new RangeCounter(range),
                            _ => operations.Iterate(r[instruction.B].Value!).GetEnumerator(),
                        };
                        break;
                    case OpCode.Next:
                        {
                            object? iterator = machine.Iterators[activation.Iterators + instruction.A];
                            if (iterator is SlotCursor counter)
                            {
                                if (!counter.MoveNext())
                                {
                                    activation.Next = instruction.C;
                                    break;
                                }

                                ThrowIfCancelled(machine);
                                r[instruction.B] = counter.Current;
                                break;
                            }

                            if (iterator is IEnumerator<ScriptValue> items)
                            {
                                if (!items.MoveNext())
                                {
                                    activation.Next = instruction.C;
                                    break;
                                }

                                ThrowIfCancelled(machine);
                                r[instruction.B] = Slot.From(items.Current);
                                break;
                            }

                            ThrowIfCancelled(machine);
                            ValueTask<ScriptValue?> next = ((IScriptStream)iterator!).Next(machine.Cancellation);
                            machine.Target = activation.Registers + instruction.B;
                            if (!next.IsCompleted)
                            {
                                machine.PendingItem = next;
                                return Pause.Item;
                            }

                            Take(machine, next.GetAwaiter().GetResult());
                            break;
                        }

                    case OpCode.CountStart:
                        StartCount(r, in instruction);
                        break;
                    case OpCode.CountNext:
                        {
                            long remaining = r[instruction.A + 1].Integer;
                            if (remaining > 0)
                            {
                                ThrowIfCancelled(machine);
                                long current = r[instruction.A].Integer;
                                Slot.StoreInteger(ref r[instruction.B], current);
                                Slot.Recount(ref r[instruction.A], unchecked(current + 1));
                                Slot.Recount(ref r[instruction.A + 1], remaining - 1);
                                activation.Next = instruction.C;
                            }

                            break;
                        }

                    case OpCode.Close:
                        {
                            object? open = machine.Iterators[activation.Iterators + instruction.A];
                            machine.Iterators[activation.Iterators + instruction.A] = null;
                            if (open is IScriptStream closing)
                            {
                                machine.PendingClose = closing.Close();
                                return Pause.Close;
                            }

                            (open as IDisposable)?.Dispose();
                            break;
                        }

                    case OpCode.BindCell:
                        machine.Cells[activation.Cells + instruction.B] = activation.Scope.FindLocal((string)instruction.Operand!) ?? new Variable((string)instruction.Operand!, VariableKind.Let);
                        break;
                    case OpCode.ListSpread:
                        ((ListValue)r[instruction.A].Reference!).Items.AddRange(operations.Iterate(r[instruction.B].Value!));
                        break;
                    case OpCode.NewArguments:
                        machine.Iterators[activation.Iterators + instruction.A] = new ArgumentBuilder();
                        break;
                    case OpCode.AddArgument:
                        {
                            ArgumentBuilder builder = (ArgumentBuilder)machine.Iterators[activation.Iterators + instruction.A]!;
                            if (instruction.Operand is string argumentName)
                            {
                                builder.Named.Add(new(argumentName, r[instruction.B]));
                            }
                            else
                            {
                                builder.Positional.Add(r[instruction.B]);
                            }

                            break;
                        }

                    case OpCode.SpreadArgument:
                        {
                            ArgumentBuilder builder = (ArgumentBuilder)machine.Iterators[activation.Iterators + instruction.A]!;
                            ScriptValue spread = r[instruction.B].Value!;
                            if (spread is MapValue or RecordValue)
                            {
                                builder.Named.AddRange(operations.SpreadMap(spread).Select(pair => new KeyValuePair<string, Slot>(pair.Key, Slot.From(pair.Value))));
                            }
                            else if (spread is ListValue spreadList)
                            {
                                builder.Positional.AddRange(spreadList.Items.ToSlots());
                            }
                            else
                            {
                                foreach (ScriptValue item in operations.Iterate(spread))
                                {
                                    builder.Positional.Add(Slot.From(item));
                                }
                            }

                            break;
                        }

                    case OpCode.CallSpread:
                        {
                            ArgumentBuilder builder = (ArgumentBuilder)machine.Iterators[activation.Iterators + instruction.C]!;
                            machine.Iterators[activation.Iterators + instruction.C] = null;
                            if (!CallBound(machine, r[instruction.B].Value!, ((CallSite)instruction.Operand!).Name, builder.ToArguments(), activation.Registers + instruction.A))
                            {
                                return Pause.Value;
                            }

                            if (machine.Depth != depth)
                            {
                                goto Moved;
                            }

                            break;
                        }

                    case OpCode.CallMethodSpread:
                        {
                            CallSite site = (CallSite)instruction.Operand!;
                            ArgumentBuilder builder = (ArgumentBuilder)machine.Iterators[activation.Iterators + instruction.C]!;
                            machine.Iterators[activation.Iterators + instruction.C] = null;
                            CallArguments arguments = builder.ToArguments();
                            if (r[site.Member].Reference is ScriptValue prepared)
                            {
                                if (!CallBound(machine, prepared, site.Name, arguments, activation.Registers + instruction.A))
                                {
                                    return Pause.Value;
                                }

                                if (machine.Depth != depth)
                                {
                                    goto Moved;
                                }

                                break;
                            }

                            ScriptValue receiver = r[instruction.B].Value!;
                            ThrowIfCancelled(machine);
                            Reveal(machine);
                            if (!Invoke(machine, CallReceiver(machine, receiver, site.Name, arguments), activation.Registers + instruction.A))
                            {
                                return Pause.Value;
                            }

                            break;
                        }

                    case OpCode.Quote:
                        r[instruction.A] = Slot.FromReference(new TextValue(QuoteForShell(r[instruction.B].Value!)));
                        break;
                    case OpCode.Command:
                        {
                            StringBuilder builder = new();
                            string?[] parts = (string?[])instruction.Operand!;
                            int register = instruction.B;
                            foreach (string? part in parts)
                            {
                                builder.Append(part ?? ((TextValue)r[register++].Reference!).Text);
                            }

                            r[instruction.A] = Slot.FromReference(new CommandValue(builder.ToString()));
                            break;
                        }

                    case OpCode.SaveScope:
                        machine.Iterators[activation.Iterators + instruction.A] = activation.Scope;
                        break;
                    case OpCode.CatchError:
                        r[instruction.A] = Slot.From(((ScriptException)machine.Iterators[activation.Iterators + instruction.B]!).Error);
                        break;
                    case OpCode.Rethrow:
                        ExceptionDispatchInfo.Capture((Exception)machine.Iterators[activation.Iterators + instruction.A]!).Throw();
                        break;
                    case OpCode.Pattern:
                        r[instruction.A] = MatchStep(machine, activation, r[instruction.B], (PatternStep)instruction.Operand!);
                        break;
                    case OpCode.NoMatch:
                        throw NoMatch(machine, r[instruction.A].Value!, (string)instruction.Operand!);
                    case OpCode.Throw:
                        throw ScriptException.FromThrown(r[instruction.A].Value!);
                    case OpCode.Fail:
                        throw ((Func<string, ScriptException>)instruction.Operand!)(activation.Function.Name);
                    case OpCode.Execute:
                        {
                            FlowSite site = (FlowSite)instruction.Operand!;
                            ExecutionFrame frame = Reveal(machine);
                            ScriptType? expected = Expected(site.Expected, machine, activation, r);
                            machine.IsInterpreting = true;
                            try
                            {
                                ValueTask<Flow> executing = Exec(site.Statement!, activation.Scope, frame, expected);
                                if (!executing.IsCompleted)
                                {
                                    machine.PendingFlow = executing;
                                    return Pause.Flow;
                                }

                                Follow(machine, executing.GetAwaiter().GetResult());
                            }
                            catch (FlowSignalException signal)
                            {
                                Follow(machine, signal.Flow);
                            }

                            machine.IsInterpreting = false;
                            break;
                        }

                    default:
                        throw new InvalidOperationException($"The instruction {instruction.Code} is not known");
                }
            }

        Moved:;
        }
    }
}
