namespace Markwardt.ControlScript;

/// <summary>
/// One pass over a function body that writes its bytecode. Whatever the pass cannot express is left to the interpreter, one statement or expression at a time.
/// </summary>
internal interface IBytecodeEmitter
{
    /// <summary>
    /// Writes the bytecode.
    /// </summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="body">The statement body, or <see langword="null" />.</param>
    /// <param name="expression">The expression body of a lambda, or <see langword="null" />.</param>
    /// <returns>The compiled body, or <see langword="null" /> when the interpreter has to run all of it.</returns>
    CompiledBody? Emit(IReadOnlyList<ParameterSyntax> parameters, BodySyntax? body, ExpressionSyntax? expression);
}

/// <summary>
/// The default emitter, good for one pass.
/// </summary>
/// <param name="evaluator">Gives the values of literals.</param>
/// <param name="walker">Looks through the syntax.</param>
/// <param name="captured">The names that need a variable cell, which the pass adds to.</param>
/// <param name="isModule">Whether the body is statements run in an existing scope, whose top level names are variables of it.</param>
internal sealed partial class BytecodeEmitter(IEvaluator evaluator, ISyntaxWalker walker, HashSet<string> captured, bool isModule = false) : IBytecodeEmitter
{
    private readonly IImplicitParameters implicits = new ImplicitParameters();
    private readonly List<Instruction> instructions = [];
    private readonly List<SourceSpan?> spans = [];
    private readonly List<BytecodeBlock> blocks = [];
    private readonly List<BytecodeLoop> loops = [];
    private readonly List<BytecodeTry> tries = [];
    private readonly List<BytecodeLoop> finallyBodies = [];
    private readonly List<TryRegion> regions = [];
    private int nesting;
    private readonly Expectation resultExpectation = new() { Kind = ExpectationKind.Result };
    private readonly Expectation callbackExpectation = new() { Kind = ExpectationKind.Result, IncludesCallback = true };
    private SourceSpan? span;
    private bool unsupported;
    private bool needsScope;
    private int registers;
    private int maximumRegisters;
    private int cells;
    private int maximumCells;
    private int iterators;
    private int maximumIterators;
    private int scopes;

    private int Next => instructions.Count;

    /// <inheritdoc />
    public CompiledBody? Emit(IReadOnlyList<ParameterSyntax> parameters, BodySyntax? body, ExpressionSyntax? expression)
    {
        needsScope = !isModule && (parameters.Any(parameter => captured.Contains(parameter.Name)) || (body is not null && Declares(body.Statements)));
        blocks.Add(new BytecodeBlock { HasScope = false, Registers = 0, Cells = 0 });
        EmitParameters(parameters);
        int result = Allocate();
        if (body is not null)
        {
            Block(body.Statements, result, resultExpectation);
        }
        else
        {
            Into(expression!, result, callbackExpectation);
        }

        Write(OpCode.Return, result);
        return unsupported
            ? null
            : new CompiledBody
            {
                Parameters = parameters,
                Instructions = [.. instructions],
                Spans = [.. spans],
                Registers = maximumRegisters,
                Cells = maximumCells,
                Iterators = maximumIterators,
                Regions = [.. regions],
                NeedsScope = needsScope,
            };
    }

    private void EmitParameters(IReadOnlyList<ParameterSyntax> parameters)
    {
        foreach (ParameterSyntax _ in parameters)
        {
            Allocate();
        }

        for (int index = 0; index < parameters.Count; index++)
        {
            ParameterSyntax parameter = parameters[index];
            if (parameter.Default is not null)
            {
                int given = Write(OpCode.JumpIfFilled, 0, index);
                Into(parameter.Default, index, parameter.Type is null ? null : TypeExpectation(parameter.Type));
                Aim(given, Next);
            }

            if (parameter.Type is not null)
            {
                Write(OpCode.CoerceParameter, index, index);
            }

            if (blocks[^1].Locals.ContainsKey(parameter.Name))
            {
                AlreadyDeclared(parameter.Name);
                return;
            }

            Declare(parameter.Name, index, VariableKind.Let, parameter.Type);
        }
    }

    private int Write(OpCode code, int a = 0, int b = 0, int c = 0, object? operand = null)
    {
        instructions.Add(new Instruction(code, a, b, c, operand));
        spans.Add(span);
        return instructions.Count - 1;
    }

    private void Aim(int jump, int target)
    {
        Instruction instruction = instructions[jump];
        instructions[jump] = instruction.Code is OpCode.Next or OpCode.CountNext ? instruction with { C = target } : instruction with { A = target };
    }

    private int Allocate()
    {
        maximumRegisters = Math.Max(maximumRegisters, registers + 1);
        return registers++;
    }

    private int AllocateCell()
    {
        maximumCells = Math.Max(maximumCells, cells + 1);
        return cells++;
    }

    private CompiledLocal? Resolve(string name)
    {
        for (int index = blocks.Count - 1; index >= 0; index--)
        {
            if (blocks[index].Locals.TryGetValue(name, out CompiledLocal? local))
            {
                return local;
            }
        }

        return null;
    }

    private void Declare(string name, int register, VariableKind kind, TypeSyntax? type, bool isPrivate = false)
    {
        if (IsCaptured(name))
        {
            CompiledLocal local = new(name, AllocateCell(), true, kind, type, isPrivate);
            Write(OpCode.DeclareCell, register, local.Slot, 0, local);
            blocks[^1].Locals[name] = local;
        }
        else
        {
            blocks[^1].Locals[name] = new CompiledLocal(name, register, false, kind, type);
        }
    }

    private bool Declares(IReadOnlyList<StatementSyntax> statements)
        => statements.Any(statement => statement is FunctionDeclarationSyntax or StateDeclarationSyntax or DeriveDeclarationSyntax || (statement is VariableDeclarationSyntax { Pattern: BindingPatternSyntax binding } && captured.Contains(binding.Name)));

    // The names a module declares at its top are variables of its scope, which everything else sees.
    private bool IsCaptured(string name)
        => captured.Contains(name) || (isModule && blocks.Count == 1);

    private void EnterBlock(bool hasScope)
    {
        blocks.Add(new BytecodeBlock { HasScope = hasScope, Registers = registers, Cells = cells });
        if (hasScope)
        {
            Write(OpCode.EnterScope);
            scopes++;
        }
    }

    private void LeaveBlock()
    {
        BytecodeBlock block = blocks[^1];
        if (block.HasScope)
        {
            Write(OpCode.LeaveScope, 1);
            scopes--;
        }

        registers = block.Registers;
        cells = block.Cells;
        blocks.RemoveAt(blocks.Count - 1);
    }

    private void Body(BodySyntax body, int target, Expectation? expected)
    {
        EnterBlock(Declares(body.Statements));
        Block(body.Statements, target, expected);
        LeaveBlock();
    }

    private void Block(IReadOnlyList<StatementSyntax> statements, int target, Expectation? expected)
    {
        foreach (FunctionDeclarationSyntax declaration in statements.OfType<FunctionDeclarationSyntax>().Where(_ => !(isModule && blocks.Count == 1)))
        {
            if (blocks[^1].Locals.ContainsKey(declaration.Name))
            {
                AlreadyDeclared(declaration.Name);
                continue;
            }

            // The function closes over the scope, so every name it uses has to be found there.
            Capture(declaration);
            captured.Add(declaration.Name);
            CompiledLocal local = new(declaration.Name, AllocateCell(), true, VariableKind.Definition, null);
            blocks[^1].Locals[declaration.Name] = local;
            Write(OpCode.Function, local.Slot, 0, 0, declaration);
        }

        if (statements.Count == 0 && target >= 0)
        {
            Write(OpCode.Null, target);
        }

        for (int index = 0; index < statements.Count; index++)
        {
            bool last = index == statements.Count - 1;
            Statement(statements[index], last ? target : -1, last ? expected : null);
        }
    }

    private void Statement(StatementSyntax statement, int target, Expectation? expected)
    {
        span = statement.Span;
        switch (statement)
        {
            case ExpressionStatementSyntax expression:
                int before = registers;
                Into(expression.Expression, target >= 0 ? target : Allocate(), expected);
                registers = before;
                return;
            case VariableDeclarationSyntax declaration:
                Variable(declaration);
                break;
            case AssignmentSyntax assignment:
                Assignment(assignment);
                break;
            case IfStatementSyntax conditional:
                If(conditional, target, expected);
                return;
            case WhileStatementSyntax loop:
                While(loop);
                break;
            case ForStatementSyntax loop:
                if (loop.Pattern is BindingPatternSyntax || CanCompile(loop.Pattern, out _))
                {
                    For(loop);
                    break;
                }

                Execute(statement, target, null);
                return;
            case ReturnStatementSyntax result:
                Return(result);
                return;
            case BreakStatementSyntax:
                Break();
                return;
            case ContinueStatementSyntax:
                Continue();
                return;
            case ThrowStatementSyntax thrown:
                int held = registers;
                int value = Operand(thrown.Value);
                span = statement.Span;
                Write(OpCode.Throw, value);
                registers = held;
                return;
            case MatchStatementSyntax match:
                Match(match, target, expected);
                return;
            case TryStatementSyntax attempt:
                Try(attempt, target, expected);
                return;
            case EffectSyntax:
                Execute(statement, target, expected);
                return;
            case StateDeclarationSyntax state:
                Reactive(statement, state.Name, VariableKind.State);
                break;
            case DeriveDeclarationSyntax derive:
                Reactive(statement, derive.Name, VariableKind.Derive);
                break;
        }

        if (target >= 0)
        {
            Write(OpCode.Null, target);
        }
    }

    private void Variable(VariableDeclarationSyntax declaration)
    {
        if (declaration.Pattern is not BindingPatternSyntax binding)
        {
            Destructure(declaration);
            return;
        }

        int mark = registers;
        int value = Allocate();
        Into(declaration.Value, value, declaration.Type is null ? null : TypeExpectation(declaration.Type));
        if (declaration.Type is not null)
        {
            Write(OpCode.CoerceDeclared, value, 0, 0, declaration);
        }

        if (blocks[^1].Locals.ContainsKey(binding.Name))
        {
            AlreadyDeclared(binding.Name);
            registers = mark;
            return;
        }

        Declare(binding.Name, value, declaration.IsConstant ? VariableKind.Constant : VariableKind.Let, declaration.Type, declaration.IsPrivate);

        // A register local keeps its register until its block ends.
        registers = IsCaptured(binding.Name) ? mark : value + 1;
    }

    private void Assignment(AssignmentSyntax assignment)
    {
        bool plain = assignment.Target switch
        {
            NameExpressionSyntax => true,
            MemberExpressionSyntax => true,
            IndexExpressionSyntax => true,
            _ => false,
        };
        if (!plain)
        {
            Execute(assignment, -1, null);
            return;
        }

        int mark = registers;
        int cellMark = cells;
        switch (assignment.Target)
        {
            case NameExpressionSyntax name:
                CompiledLocal? local = Resolve(name.Name);
                if (local is { IsCell: false })
                {
                    AssignRegister(assignment, local);
                    break;
                }

                int cell = local?.Slot ?? AllocateCell();
                if (local is null)
                {
                    Write(OpCode.FindName, 0, cell, 0, Site(name.Name, false));
                }

                Assign(assignment, into => Write(OpCode.LoadCell, into, cell), value => Write(OpCode.StoreCell, value, cell), new Expectation { Kind = ExpectationKind.Variable, Register = cell });
                break;
            case MemberExpressionSyntax member:
                int owner = Operand(member.Target);
                Assign(assignment, into => Write(OpCode.GetMember, into, owner, 0, new MemberSite(member.Name)), value => Write(OpCode.SetMember, 0, owner, value, new MemberSite(member.Name)), new Expectation { Kind = ExpectationKind.Field, Register = owner, Name = member.Name });
                break;
            case IndexExpressionSyntax index:
                int container = Operand(index.Target);
                int key = Operand(index.Index);
                Assign(assignment, into => Write(OpCode.GetIndex, into, container, key), value => Write(OpCode.SetIndex, container, key, value), null);
                break;
        }

        registers = mark;
        cells = cellMark;
    }

    private void Assign(AssignmentSyntax assignment, Func<int, int> read, Func<int, int> write, Expectation? expected)
    {
        switch (assignment.Operator)
        {
            case AssignmentOperator.Assign:
                write(Operand(assignment.Value, expected));
                break;
            case AssignmentOperator.CoalesceAssign:
                int current = Allocate();
                read(current);
                int skip = Write(OpCode.JumpIfNotNull, 0, current);
                write(Operand(assignment.Value, expected));
                Aim(skip, Next);
                break;
            default:
                int before = Allocate();
                read(before);
                (OpCode code, int operand) = Calculation(assignment);
                int result = Allocate();
                span = assignment.Span;
                Write(code, result, before, operand);
                write(result);
                break;
        }
    }

    private void AssignRegister(AssignmentSyntax assignment, CompiledLocal local)
    {
        void Store(int value)
        {
            if (local.Kind == VariableKind.Constant)
            {
                Write(OpCode.Fail, 0, 0, 0, (Func<string, ScriptException>)(_ => ScriptException.ReferenceError($"Cannot assign to the constant '{local.Name}'")));
                return;
            }

            if (local.Type is not null)
            {
                Write(OpCode.CoerceAssigned, value, 0, 0, local.Type);
            }

            Write(OpCode.Move, local.Slot, value);
        }

        switch (assignment.Operator)
        {
            case AssignmentOperator.Assign:
                int assigned = Allocate();
                Into(assignment.Value, assigned, local.Type is null ? null : TypeExpectation(local.Type));
                Store(assigned);
                break;
            case AssignmentOperator.CoalesceAssign:
                int skip = Write(OpCode.JumpIfNotNull, 0, local.Slot);
                int fallback = Allocate();
                Into(assignment.Value, fallback, local.Type is null ? null : TypeExpectation(local.Type));
                Store(fallback);
                Aim(skip, Next);
                break;
            default:
                (OpCode code, int operand) = Calculation(assignment);
                span = assignment.Span;
                if (local.Type is null && local.Kind != VariableKind.Constant)
                {
                    Write(code, local.Slot, local.Slot, operand);
                    break;
                }

                int result = Allocate();
                Write(code, result, local.Slot, operand);
                Store(result);
                break;
        }
    }

    // The instruction of a compound assignment and its last operand, which for adding a literal is the number itself.
    private (OpCode Code, int Operand) Calculation(AssignmentSyntax assignment)
        => assignment.Operator switch
        {
            AssignmentOperator.AddAssign when Immediate(assignment.Value) is int amount => (OpCode.AddInteger, amount),
            AssignmentOperator.SubtractAssign when Immediate(assignment.Value) is int amount => (OpCode.SubtractInteger, amount),
            _ => (Compound(assignment.Operator), Operand(assignment.Value)),
        };

    private int? Immediate(ExpressionSyntax expression)
        => expression switch
        {
            GroupExpressionSyntax group => Immediate(group.Inner),
            IntegerLiteralSyntax { Value: >= int.MinValue and <= int.MaxValue } integer => (int)integer.Value,
            _ => null,
        };

    private OpCode Compound(AssignmentOperator op)
        => op switch
        {
            AssignmentOperator.AddAssign => OpCode.Add,
            AssignmentOperator.SubtractAssign => OpCode.Subtract,
            AssignmentOperator.MultiplyAssign => OpCode.Multiply,
            AssignmentOperator.DivideAssign => OpCode.Divide,
            AssignmentOperator.RemainderAssign => OpCode.Remainder,
            _ => OpCode.Power,
        };

    private void If(IfStatementSyntax statement, int target, Expectation? expected)
    {
        List<int> ends = [];
        foreach (IfBranchSyntax branch in statement.Branches)
        {
            int skip = Condition(branch.Condition);
            Body(branch.Body, target, expected);
            ends.Add(Write(OpCode.Jump));
            Aim(skip, Next);
        }

        if (statement.ElseBody is not null)
        {
            Body(statement.ElseBody, target, expected);
        }
        else if (target >= 0)
        {
            Write(OpCode.Null, target);
        }

        foreach (int end in ends)
        {
            Aim(end, Next);
        }
    }

    // Writes the jump taken when the condition is false, and returns it to be aimed. A comparison does it in one instruction.
    private int Condition(ExpressionSyntax condition)
    {
        if (condition is GroupExpressionSyntax group)
        {
            return Condition(group.Inner);
        }

        int mark = registers;
        int jump;
        if (condition is BinaryExpressionSyntax binary && Branch(binary.Operator) is OpCode branch)
        {
            (int left, int right) = Operands(binary);
            jump = Write(branch, 0, left, right);
        }
        else
        {
            jump = Write(OpCode.JumpIfFalse, 0, Operand(condition));
        }

        registers = mark;
        return jump;
    }

    private OpCode? Branch(BinaryOperator op)
        => op switch
        {
            BinaryOperator.Less => OpCode.JumpUnlessLess,
            BinaryOperator.LessOrEqual => OpCode.JumpUnlessLessOrEqual,
            BinaryOperator.Greater => OpCode.JumpUnlessGreater,
            BinaryOperator.GreaterOrEqual => OpCode.JumpUnlessGreaterOrEqual,
            BinaryOperator.Equal => OpCode.JumpUnlessEqual,
            BinaryOperator.NotEqual => OpCode.JumpUnlessNotEqual,
            _ => null,
        };

    private void While(WhileStatementSyntax statement)
    {
        int head = Next;
        int exit = Condition(statement.Condition);
        Write(OpCode.CheckCancellation);
        BytecodeLoop loop = new() { Scopes = scopes, Iterator = -1, Order = nesting++ };
        loops.Add(loop);
        Body(statement.Body, -1, null);
        Write(OpCode.Jump, head);
        loops.RemoveAt(loops.Count - 1);
        Aim(exit, Next);
        foreach (int jump in loop.Breaks)
        {
            Aim(jump, Next);
        }

        foreach (int jump in loop.Continues)
        {
            Aim(jump, head);
        }
    }

    // A range written in the loop itself is counted in two registers, so no range or iterator is made and each round is one instruction.
    private void Count(ForStatementSyntax statement, BindingPatternSyntax binding, RangeExpressionSyntax range)
    {
        int mark = registers;
        int next = Allocate();
        int remaining = Allocate();
        int first = Operand(range.Start!);
        int end = Operand(range.End!);
        Write(OpCode.CountStart, next, first, end, range.IsInclusive);
        registers = remaining + 1;
        int item = Allocate();
        int enter = Write(OpCode.Jump);
        int head = Next;
        BytecodeLoop loop = new() { Scopes = scopes, Iterator = -1, Order = nesting++ };
        loops.Add(loop);
        EnterBlock(captured.Contains(binding.Name) || Declares(statement.Body.Statements));
        Declare(binding.Name, item, VariableKind.Let, null);
        Block(statement.Body.Statements, -1, null);
        LeaveBlock();
        loops.RemoveAt(loops.Count - 1);
        int test = Next;
        span = statement.Span;
        Write(OpCode.CountNext, next, item, head);
        Aim(enter, test);
        foreach (int jump in loop.Breaks)
        {
            Aim(jump, Next);
        }

        foreach (int jump in loop.Continues)
        {
            Aim(jump, test);
        }

        registers = mark;
    }

    private RangeExpressionSyntax? Counted(ExpressionSyntax iterable)
        => iterable switch
        {
            GroupExpressionSyntax group => Counted(group.Inner),
            RangeExpressionSyntax { Start: not null, End: not null } range => range,
            _ => null,
        };

    private void For(ForStatementSyntax statement)
    {
        if (statement.Pattern is BindingPatternSyntax simple && Counted(statement.Iterable) is { } counted)
        {
            Count(statement, simple, counted);
            return;
        }

        int mark = registers;
        int iterable = Operand(statement.Iterable);
        int iterator = iterators++;
        maximumIterators = Math.Max(maximumIterators, iterators);
        span = statement.Span;
        Write(OpCode.Iterate, iterator, iterable);
        int item = Allocate();
        int head = Write(OpCode.Next, iterator, item);
        BytecodeLoop loop = new() { Scopes = scopes, Iterator = iterator, Order = nesting++ };
        loops.Add(loop);
        if (statement.Pattern is BindingPatternSyntax binding)
        {
            EnterBlock(captured.Contains(binding.Name) || Declares(statement.Body.Statements));
            Declare(binding.Name, item, VariableKind.Let, null);
        }
        else
        {
            Dictionary<string, int> bindings = ForPattern(statement.Pattern, item)!;
            EnterBlock(bindings.Keys.Any(captured.Contains) || Declares(statement.Body.Statements));
            DeclareAll(bindings);
        }

        Block(statement.Body.Statements, -1, null);
        LeaveBlock();
        Write(OpCode.Jump, head);
        loops.RemoveAt(loops.Count - 1);
        Aim(head, Next);
        Write(OpCode.Close, iterator);
        foreach (int jump in loop.Breaks)
        {
            Aim(jump, Next);
        }

        foreach (int jump in loop.Continues)
        {
            Aim(jump, head);
        }

        iterators--;
        registers = mark;
    }

    private void Return(ReturnStatementSyntax statement)
    {
        int mark = registers;
        int value;
        if (statement.Value is null)
        {
            value = Allocate();
            Write(OpCode.Null, value);
        }
        else
        {
            value = Operand(statement.Value, resultExpectation);
        }

        if (finallyBodies.Count == 0 && tries.Exists(open => open.Finally is not null))
        {
            int held = Allocate();
            Write(OpCode.Move, held, value);
            value = held;
        }

        ReturnFrom(value);
        registers = mark;
    }

    private void ReturnFrom(int value)
    {
        if (finallyBodies.Count > 0)
        {
            BytecodeLoop body = finallyBodies[^1];
            RunExits(body.Order, true);
            Leave(body);
            body.Breaks.Add(Write(OpCode.Jump));
            return;
        }

        RunExits(-1, true);
        Write(OpCode.Return, value);
    }

    private void Break()
    {
        if (loops.Count == 0)
        {
            Write(OpCode.Fail, 0, 0, 0, (Func<string, ScriptException>)(function => ScriptException.ValueError($"'break' is used outside of a loop in {function}")));
            return;
        }

        BytecodeLoop loop = loops[^1];
        RunExits(loop.Order, false);
        Leave(loop);
        if (loop.Iterator >= 0)
        {
            Write(OpCode.Close, loop.Iterator);
        }

        loop.Breaks.Add(Write(OpCode.Jump));
    }

    private void Continue()
    {
        if (loops.Count == 0)
        {
            Write(OpCode.Fail, 0, 0, 0, (Func<string, ScriptException>)(function => ScriptException.ValueError($"'continue' is used outside of a loop in {function}")));
            return;
        }

        RunExits(loops[^1].Order, false);
        Leave(loops[^1]);
        loops[^1].Continues.Add(Write(OpCode.Jump));
    }

    private void Leave(BytecodeLoop loop)
    {
        if (scopes > loop.Scopes)
        {
            Write(OpCode.LeaveScope, scopes - loop.Scopes);
        }
    }

    private void Capture(SyntaxNode node)
    {
        foreach (SyntaxNode child in walker.Descendants(node))
        {
            switch (child)
            {
                case NameExpressionSyntax name:
                    captured.Add(name.Name);
                    break;
                case ImplicitParameterSyntax:
                    captured.Add("_");
                    break;
                case MemberPatternSyntax member:
                    captured.Add(member.Path.Split('.')[0]);
                    break;
            }
        }
    }

    private void Execute(StatementSyntax statement, int target, Expectation? expected)
    {
        Capture(statement);
        int mark = registers;
        int result = target >= 0 ? target : Allocate();
        FlowSite site = new() { Statement = statement, Expected = expected };
        Write(OpCode.Execute, result, 0, 0, site);
        Land(statement, site, result);
        registers = mark;
    }

    // Writes the places compiled code goes on at when what the interpreter ran ended in return, break or continue.
    private void Land(SyntaxNode node, FlowSite site, int result)
    {
        bool returns = false;
        bool breaks = false;
        bool continues = false;
        foreach (SyntaxNode child in walker.Descendants(node))
        {
            returns |= child is ReturnStatementSyntax;
            breaks |= child is BreakStatementSyntax;
            continues |= child is ContinueStatementSyntax;
        }

        if (!returns && !breaks && !continues)
        {
            return;
        }

        int over = Write(OpCode.Jump);
        if (returns)
        {
            site.Return = Next;
            ReturnFrom(result);
        }

        if (breaks)
        {
            site.Break = Next;
            Break();
        }

        if (continues)
        {
            site.Continue = Next;
            Continue();
        }

        Aim(over, Next);
    }

    private bool IsOptionalChain(ExpressionSyntax expression)
        => expression switch
        {
            MemberExpressionSyntax member => member.IsOptional || IsOptionalChain(member.Target),
            IndexExpressionSyntax index => index.IsOptional || IsOptionalChain(index.Target),
            SliceExpressionSyntax slice => slice.IsOptional || IsOptionalChain(slice.Target),
            CallExpressionSyntax call => call.IsOptional || IsOptionalChain(call.Callee),
            _ => false,
        };

    private NameSite Site(string name, bool isImplicit)
        => new(name, [.. blocks.SelectMany(block => block.Locals.Keys)], isImplicit);

    private int Operand(ExpressionSyntax expression, Expectation? expected = null)
    {
        switch (expression)
        {
            case GroupExpressionSyntax group:
                return Operand(group.Inner, expected);
            case NameExpressionSyntax name when Resolve(name.Name) is { IsCell: false } local:
                return local.Slot;
            case ImplicitParameterSyntax when Resolve("_") is { IsCell: false } local:
                return local.Slot;
            default:
                int register = Allocate();
                Into(expression, register, expected);
                return register;
        }
    }

    // The target is never a visible local, so it may be written before the whole expression has been evaluated.
    private void Into(ExpressionSyntax expression, int target, Expectation? expected = null)
    {
        int mark = registers;
        switch (expression)
        {
            case EnumerationShorthandSyntax shorthand:
                Write(OpCode.Shorthand, target, 0, 0, new ShorthandSite(shorthand.Name, expected));
                break;
            case StringLiteralSyntax text when text.Parts.Any(part => part is InterpolationPartSyntax):
                Interpolation(text, target);
                break;
            case CommandLiteralSyntax command:
                Command(command, target);
                break;
            case LiteralSyntax literal:
                Write(OpCode.Constant, target, 0, 0, Slot.From(evaluator.EvaluateLiteral(literal)));
                break;
            case NameExpressionSyntax name:
                Load(name.Name, target, false);
                break;
            case ImplicitParameterSyntax:
                Load("_", target, true);
                break;
            case GroupExpressionSyntax group:
                Into(group.Inner, target, expected);
                break;
            case UnaryExpressionSyntax unary:
                int operand = Operand(unary.Operand);
                span = unary.Span;
                Write(unary.Operator == UnaryOperator.Negate ? OpCode.Negate : OpCode.Not, target, operand);
                break;
            case BinaryExpressionSyntax binary:
                Binary(binary, target, expected);
                break;
            case InlineIfExpressionSyntax conditional:
                int skip = Condition(conditional.Condition);
                Into(conditional.Then, target, expected);
                int end = Write(OpCode.Jump);
                Aim(skip, Next);
                if (conditional.Else is null)
                {
                    Write(OpCode.Null, target);
                }
                else
                {
                    Into(conditional.Else, target, expected);
                }

                Aim(end, Next);
                break;
            case IsExpressionSyntax test:
                Write(OpCode.IsType, target, Operand(test.Operand), 0, test.Type);
                break;
            case LambdaExpressionSyntax lambda:
                Capture(lambda);
                Write(expected is null ? OpCode.Lambda : OpCode.TypedLambda, target, 0, 0, new LambdaSite(lambda, expected));

                break;
            case ListExpressionSyntax list:
                Write(OpCode.NewList, target);
                foreach (ExpressionSyntax element in list.Elements)
                {
                    if (element is SpreadSyntax spread)
                    {
                        Write(OpCode.ListSpread, target, Operand(spread.Operand));
                    }
                    else
                    {
                        Write(OpCode.ListAdd, target, Operand(element, expected is null ? null : new Expectation { Kind = ExpectationKind.Element, Parent = expected }));
                    }

                    registers = mark;
                }

                break;
            case RangeExpressionSyntax range:
                int start = range.Start is null ? -1 : Operand(range.Start);
                int stop = range.End is null ? -1 : Operand(range.End);
                Write(OpCode.Range, target, start, stop, range.IsInclusive);
                break;
            case MemberExpressionSyntax or IndexExpressionSyntax or SliceExpressionSyntax or CallExpressionSyntax:
                Postfix(expression, target);
                break;
            case BlockExpressionSyntax block:
                EnterBlock(Declares(block.Statements));
                Block(block.Statements, target, expected);
                LeaveBlock();
                break;
            default:
                Write(OpCode.Fail, 0, 0, 0, (Func<string, ScriptException>)(_ => ScriptException.UnsupportedError($"Cannot evaluate {expression.GetType().Name}")));
                break;
        }

        registers = mark;
    }

    // An argument that uses _ is a lambda, unless its _ is one bound around the call.
    private bool IsImplicitLambda(ExpressionSyntax argument)
        => argument is not LambdaExpressionSyntax && implicits.Uses(argument) && !(Resolve("_") is not null && implicits.ReachesBare(argument));

    private void Load(string name, int target, bool isImplicit)
    {
        switch (Resolve(name))
        {
            case { IsCell: true } cell:
                Write(OpCode.LoadCell, target, cell.Slot);
                break;
            case CompiledLocal local:
                Write(OpCode.Move, target, local.Slot);
                break;
            default:
                Write(OpCode.LoadName, target, 0, 0, Site(name, isImplicit));
                break;
        }
    }

    private void Interpolation(StringLiteralSyntax text, int target)
    {
        List<string?> parts = [];
        int first = registers;
        foreach (StringPartSyntax part in text.Parts)
        {
            if (part is InterpolationPartSyntax interpolation)
            {
                int register = Allocate();
                Into(interpolation.Expression, register);

                // The text is taken at once, because a later part may change a list or map this one shows.
                Write(OpCode.Text, register, register);
                parts.Add(null);
            }
            else
            {
                parts.Add(((TextPartSyntax)part).Text);
            }
        }

        Write(OpCode.Interpolate, target, first, parts.Count, parts.ToArray());
    }

    private void Binary(BinaryExpressionSyntax binary, int target, Expectation? expected)
    {
        switch (binary.Operator)
        {
            case BinaryOperator.And or BinaryOperator.Or:
                Into(binary.Left, target);
                Write(OpCode.Truth, target, target);
                int test = Write(OpCode.JumpIfFalse, 0, target);
                int done = binary.Operator == BinaryOperator.Or ? Write(OpCode.Jump) : -1;
                if (done >= 0)
                {
                    Aim(test, Next);
                }

                Into(binary.Right, target);
                Write(OpCode.Truth, target, target);
                Aim(done >= 0 ? done : test, Next);
                break;
            case BinaryOperator.Coalesce:
                Into(binary.Left, target, expected);
                int skip = Write(OpCode.JumpIfNotNull, 0, target);
                Into(binary.Right, target, expected);
                Aim(skip, Next);
                break;
            case BinaryOperator.Pipe:
                Pipe(binary, target);
                break;
            case BinaryOperator.Add or BinaryOperator.Subtract when Immediate(binary.Right) is int amount:
                int source = Operand(binary.Left);
                span = binary.Span;
                Write(binary.Operator == BinaryOperator.Add ? OpCode.AddInteger : OpCode.SubtractInteger, target, source, amount);
                break;
            default:
                (int left, int right) = Operands(binary);
                Write(Operation(binary.Operator), target, left, right);
                break;
        }
    }

    // Evaluates both sides of a binary operator, and notes where the operator is for the errors it can raise.
    private (int Left, int Right) Operands(BinaryExpressionSyntax binary)
    {
        int left;
        int right;
        if (binary.Operator is BinaryOperator.Equal or BinaryOperator.NotEqual && IsShorthand(binary.Left) && !IsShorthand(binary.Right))
        {
            right = Operand(binary.Right);
            left = Operand(binary.Left, new Expectation { Kind = ExpectationKind.Like, Register = right });
        }
        else
        {
            left = Operand(binary.Left);
            right = Operand(binary.Right, binary.Operator is BinaryOperator.Equal or BinaryOperator.NotEqual ? new Expectation { Kind = ExpectationKind.Like, Register = left } : null);
        }

        if (binary.Operator is not (BinaryOperator.Equal or BinaryOperator.NotEqual))
        {
            span = binary.Span;
        }

        return (left, right);
    }

    private OpCode Operation(BinaryOperator op)
    {
        switch (op)
        {
            case BinaryOperator.Add:
                return OpCode.Add;
            case BinaryOperator.Subtract:
                return OpCode.Subtract;
            case BinaryOperator.Multiply:
                return OpCode.Multiply;
            case BinaryOperator.Divide:
                return OpCode.Divide;
            case BinaryOperator.Remainder:
                return OpCode.Remainder;
            case BinaryOperator.Power:
                return OpCode.Power;
            case BinaryOperator.Less:
                return OpCode.Less;
            case BinaryOperator.LessOrEqual:
                return OpCode.LessOrEqual;
            case BinaryOperator.Greater:
                return OpCode.Greater;
            case BinaryOperator.GreaterOrEqual:
                return OpCode.GreaterOrEqual;
            case BinaryOperator.Equal:
                return OpCode.Equal;
            case BinaryOperator.NotEqual:
                return OpCode.NotEqual;
            case BinaryOperator.In:
                return OpCode.In;
            default:
                unsupported = true;
                return OpCode.Fail;
        }
    }

    private bool IsShorthand(ExpressionSyntax expression)
        => expression is EnumerationShorthandSyntax || (expression is GroupExpressionSyntax group && IsShorthand(group.Inner));

    private Expectation TypeExpectation(TypeSyntax type)
        => new() { Kind = ExpectationKind.Type, Type = type };

    private string Describe(ExpressionSyntax callee)
        => callee switch
        {
            NameExpressionSyntax name => name.Name,
            MemberExpressionSyntax member => $"{Describe(member.Target)}.{member.Name}",
            _ => "value",
        };
}
