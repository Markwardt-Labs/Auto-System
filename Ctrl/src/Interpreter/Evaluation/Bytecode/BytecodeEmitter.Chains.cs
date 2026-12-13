namespace Markwardt.ControlScript;

internal sealed partial class BytecodeEmitter
{
    /// <summary>
    /// Compiles a member access, index, slice or call, with the short circuit of any optional hop in it: when one finds <c>null</c>, the rest of the chain is skipped and the result is <c>null</c>.
    /// </summary>
    /// <param name="expression">The postfix expression.</param>
    /// <param name="target">The register for the result.</param>
    private void Postfix(ExpressionSyntax expression, int target)
    {
        if (!IsOptionalChain(expression))
        {
            ChainInto(expression, target, null);
            return;
        }

        List<int> exits = [];
        ChainInto(expression, target, exits);
        Land(exits, target);
    }

    /// <summary>
    /// Writes the place the jumps of a short circuited chain arrive at, which gives <c>null</c>; the normal path jumps over it.
    /// </summary>
    /// <param name="exits">The jumps taken when an optional hop found <c>null</c>.</param>
    /// <param name="target">The register for the result.</param>
    private void Land(List<int> exits, int target)
    {
        int over = Write(OpCode.Jump);
        foreach (int exit in exits)
        {
            Aim(exit, Next);
        }

        Write(OpCode.Null, target);
        Aim(over, Next);
    }

    /// <summary>
    /// Compiles one link of a chain.
    /// </summary>
    /// <param name="expression">The member, index, slice or call.</param>
    /// <param name="target">The register for the result.</param>
    /// <param name="exits">The jumps taken when an optional hop found <c>null</c>, or <see langword="null" /> when the chain has no optional hop.</param>
    private void ChainInto(ExpressionSyntax expression, int target, List<int>? exits)
    {
        int mark = registers;
        switch (expression)
        {
            case MemberExpressionSyntax member:
                int owner = ChainOperand(member.Target, exits);
                Optional(member.IsOptional, owner, exits);
                span = member.Span;
                Write(OpCode.GetMember, target, owner, 0, new MemberSite(member.Name));
                break;
            case IndexExpressionSyntax index:
                int container = ChainOperand(index.Target, exits);
                Optional(index.IsOptional, container, exits);
                int key = Operand(index.Index);
                span = index.Span;
                Write(OpCode.GetIndex, target, container, key);
                break;
            case SliceExpressionSyntax slice:
                int sliced = ChainOperand(slice.Target, exits);
                Optional(slice.IsOptional, sliced, exits);
                int range = Operand(slice.Range);
                span = slice.Span;
                Write(OpCode.GetIndex, target, sliced, range);
                break;
            case CallExpressionSyntax call:
                Call(call, target, -1, exits);
                break;
        }

        registers = mark;
    }

    private void Optional(bool isOptional, int register, List<int>? exits)
    {
        if (isOptional)
        {
            exits!.Add(Write(OpCode.JumpIfNull, 0, register));
        }
    }

    private int ChainOperand(ExpressionSyntax expression, List<int>? exits)
    {
        if (exits is not null && expression is MemberExpressionSyntax or IndexExpressionSyntax or SliceExpressionSyntax or CallExpressionSyntax)
        {
            int register = Allocate();
            ChainInto(expression, register, exits);
            return register;
        }

        return Operand(expression);
    }

    private void Pipe(BinaryExpressionSyntax pipe, int target)
    {
        int input = Allocate();
        Into(pipe.Left, input);
        ExpressionSyntax right = pipe.Right is GroupExpressionSyntax group ? group.Inner : pipe.Right;
        if (right is CallExpressionSyntax call)
        {
            if (!IsOptionalChain(call))
            {
                Call(call, target, input, null);
                return;
            }

            List<int> exits = [];
            Call(call, target, input, exits);
            Land(exits, target);
            return;
        }

        int callee = Operand(right);
        Write(OpCode.CheckCallable, 0, callee, 0, "value");
        int first = Allocate();
        Write(OpCode.Move, first, input);
        span = right.Span;
        Write(OpCode.Call, target, callee, first, new CallSite { Count = 1, Names = null, Name = "value" });
    }

    private void Call(CallExpressionSyntax call, int target, int piped, List<int>? exits)
    {
        int callee;
        int member = -1;
        int prepare = -1;
        if (call.Callee is MemberExpressionSyntax access && !call.IsOptional)
        {
            callee = ChainOperand(access.Target, exits);
            Optional(access.IsOptional, callee, exits);
            member = Allocate();
            span = access.Span;
            prepare = Write(OpCode.PrepareMethod, member, callee);
        }
        else
        {
            callee = ChainOperand(call.Callee, exits);
            Optional(call.IsOptional, callee, exits);
            Write(OpCode.CheckCallable, 0, callee, 0, Describe(call.Callee));
        }

        string name = call.Callee is MemberExpressionSyntax method ? method.Name : Describe(call.Callee);
        if (call.Arguments.Any(argument => argument.Value is SpreadSyntax))
        {
            SpreadCall(call, target, piped, callee, member, prepare, name);
            return;
        }

        int first = registers;
        List<string?> names = [];
        if (piped >= 0)
        {
            Write(OpCode.Move, Allocate(), piped);
            names.Add(null);
        }

        foreach (ArgumentSyntax argument in call.Arguments)
        {
            int register = Allocate();
            Argument(argument.Value, register, new Expectation { Kind = ExpectationKind.Argument, Register = callee, Method = member, Name = name, Position = argument.Name is null ? names.Count(entry => entry is null) : -1, Argument = argument.Name });
            registers = register + 1;
            names.Add(argument.Name);
        }

        span = call.Span;
        CallSite site = new()
        {
            Count = names.Count,
            Names = names.Any(name => name is not null) ? names : null,
            Name = name,
            Member = member,
        };
        Prepared(prepare, site);
        Write(member < 0 ? OpCode.Call : OpCode.CallMethod, target, callee, first, site);
    }

    // The instruction that prepares a method call shares its site, which is only complete after the arguments are emitted.
    private void Prepared(int prepare, CallSite site)
    {
        if (prepare >= 0)
        {
            instructions[prepare] = instructions[prepare] with { Operand = site };
        }
    }

    private void SpreadCall(CallExpressionSyntax call, int target, int piped, int callee, int member, int prepare, string name)
    {
        int arguments = iterators++;
        maximumIterators = Math.Max(maximumIterators, iterators);
        Write(OpCode.NewArguments, arguments);
        if (piped >= 0)
        {
            Write(OpCode.AddArgument, arguments, piped);
        }

        foreach (ArgumentSyntax argument in call.Arguments)
        {
            int register = Allocate();
            if (argument.Value is SpreadSyntax spread)
            {
                Into(spread.Operand, register);
                Write(OpCode.SpreadArgument, arguments, register);
            }
            else
            {
                Argument(argument.Value, register, new Expectation { Kind = ExpectationKind.Argument, Register = callee, Method = member, Name = name, Position = argument.Name is null ? -2 : -1, Argument = argument.Name, Builder = arguments });
                Write(OpCode.AddArgument, arguments, register, 0, argument.Name);
            }

            registers = register;
        }

        span = call.Span;
        CallSite site = new() { Count = 0, Names = null, Name = name, Member = member };
        Prepared(prepare, site);
        Write(member < 0 ? OpCode.CallSpread : OpCode.CallMethodSpread, target, callee, arguments, site);
        iterators--;
    }

    // An argument that uses _ is a lambda, unless its _ is one bound around the call.
    private void Argument(ExpressionSyntax value, int register, Expectation expected)
    {
        if (IsImplicitLambda(value))
        {
            Capture(value);
            Write(OpCode.ImplicitLambda, register, 0, 0, value);
        }
        else
        {
            Into(value, register, expected);
        }
    }

    private void Command(CommandLiteralSyntax command, int target)
    {
        List<string?> parts = [];
        int first = registers;
        foreach (StringPartSyntax part in command.Parts)
        {
            if (part is InterpolationPartSyntax interpolation)
            {
                int register = Allocate();
                Into(interpolation.Expression, register);
                Write(interpolation.IsRaw ? OpCode.Text : OpCode.Quote, register, register);
                parts.Add(null);
            }
            else
            {
                parts.Add(((TextPartSyntax)part).Text);
            }
        }

        Write(OpCode.Command, target, first, parts.Count, parts.ToArray());
    }

    private void AlreadyDeclared(string name)
        => Write(OpCode.Fail, 0, 0, 0, (Func<string, ScriptException>)(_ => ScriptException.ReferenceError($"'{name}' is already declared in this scope")));

    private void Reactive(StatementSyntax statement, string name, VariableKind kind)
        => Interpreted(statement, [name], kind);

    // The interpreter declares the names in the scope, so they live in cells that are bound once it has.
    private void Interpreted(StatementSyntax statement, IEnumerable<string> names, VariableKind kind)
    {
        List<string> declared = [.. names];
        bool duplicate = declared.Exists(name => blocks[^1].Locals.ContainsKey(name));
        Execute(statement, -1, null);
        if (duplicate)
        {
            AlreadyDeclared(declared.First(name => blocks[^1].Locals.ContainsKey(name)));
            return;
        }

        foreach (string name in declared)
        {
            CompiledLocal local = new(name, AllocateCell(), true, kind, null);
            Write(OpCode.BindCell, 0, local.Slot, 0, name);
            blocks[^1].Locals[name] = local;
        }
    }
}
