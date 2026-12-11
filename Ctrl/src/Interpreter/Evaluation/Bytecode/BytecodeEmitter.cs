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
internal sealed class BytecodeEmitter(IEvaluator evaluator, ISyntaxWalker walker, HashSet<string> captured) : IBytecodeEmitter
{
    private readonly IImplicitParameters implicits = new ImplicitParameters();
    private readonly List<Instruction> instructions = [];
    private readonly List<SourceSpan?> spans = [];
    private readonly List<BytecodeBlock> blocks = [];
    private readonly List<BytecodeLoop> loops = [];
    private readonly Dictionary<SyntaxNode, bool> shorthands = new(ReferenceEqualityComparer.Instance);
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
        needsScope = parameters.Any(parameter => captured.Contains(parameter.Name)) || (body is not null && Declares(body.Statements));
        blocks.Add(new BytecodeBlock { HasScope = false, Registers = 0, Cells = 0 });
        EmitParameters(parameters);
        int result = Allocate();
        if (body is not null)
        {
            Block(body.Statements, result, true);
        }
        else if (HasShorthand(expression!))
        {
            unsupported = true;
        }
        else
        {
            Into(expression!, result);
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
            if (blocks[^1].Locals.ContainsKey(parameter.Name))
            {
                unsupported = true;
                return;
            }

            if (parameter.Default is not null)
            {
                Capture(parameter.Default);
                Write(OpCode.Default, index, index);
            }

            if (parameter.Type is not null)
            {
                Write(OpCode.CoerceParameter, index, index);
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
        instructions[jump] = instruction.Code == OpCode.Next ? instruction with { C = target } : instruction with { A = target };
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

    private void Declare(string name, int register, VariableKind kind, TypeSyntax? type)
    {
        if (captured.Contains(name))
        {
            CompiledLocal local = new(name, AllocateCell(), true, kind, type);
            Write(OpCode.DeclareCell, register, local.Slot, 0, local);
            blocks[^1].Locals[name] = local;
        }
        else
        {
            blocks[^1].Locals[name] = new CompiledLocal(name, register, false, kind, type);
        }
    }

    private bool Declares(IReadOnlyList<StatementSyntax> statements)
        => statements.Any(statement => statement is FunctionDeclarationSyntax || (statement is VariableDeclarationSyntax { Pattern: BindingPatternSyntax binding } && captured.Contains(binding.Name)));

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

    private void Body(BodySyntax body, int target, bool isResult)
    {
        EnterBlock(Declares(body.Statements));
        Block(body.Statements, target, isResult);
        LeaveBlock();
    }

    private void Block(IReadOnlyList<StatementSyntax> statements, int target, bool isResult)
    {
        foreach (FunctionDeclarationSyntax declaration in statements.OfType<FunctionDeclarationSyntax>())
        {
            if (blocks[^1].Locals.ContainsKey(declaration.Name))
            {
                unsupported = true;
                return;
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
            Statement(statements[index], last ? target : -1, isResult && last);
        }
    }

    private void Statement(StatementSyntax statement, int target, bool isResult)
    {
        span = statement.Span;
        switch (statement)
        {
            case ExpressionStatementSyntax expression:
                if (isResult && NeedsContext(expression.Expression))
                {
                    Execute(statement, target, isResult);
                }
                else
                {
                    int mark = registers;
                    Into(expression.Expression, target >= 0 ? target : Allocate());
                    registers = mark;
                }

                return;
            case VariableDeclarationSyntax declaration:
                Variable(declaration);
                break;
            case AssignmentSyntax assignment:
                Assignment(assignment);
                break;
            case IfStatementSyntax conditional:
                If(conditional, target, isResult);
                return;
            case WhileStatementSyntax loop:
                While(loop);
                break;
            case ForStatementSyntax loop:
                if (loop.Pattern is BindingPatternSyntax binding)
                {
                    For(loop, binding.Name);
                    break;
                }

                Execute(statement, target, false);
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
            case MatchStatementSyntax or TryStatementSyntax or EffectSyntax:
                Execute(statement, target, isResult);
                return;
            case StateDeclarationSyntax or DeriveDeclarationSyntax:
                unsupported = true;
                return;
        }

        if (target >= 0)
        {
            Write(OpCode.Null, target);
        }
    }

    private void Variable(VariableDeclarationSyntax declaration)
    {
        if (declaration.Pattern is not BindingPatternSyntax binding || blocks[^1].Locals.ContainsKey(binding.Name))
        {
            unsupported = true;
            return;
        }

        int mark = registers;
        int value = Allocate();
        if (NeedsContext(declaration.Value))
        {
            Evaluate(declaration.Value, value, declaration.Type);
        }
        else
        {
            Into(declaration.Value, value);
        }

        if (declaration.Type is not null)
        {
            Write(OpCode.CoerceDeclared, value, 0, 0, declaration);
        }

        Declare(binding.Name, value, declaration.IsConstant ? VariableKind.Constant : VariableKind.Let, declaration.Type);

        // A register local keeps its register until its block ends.
        registers = captured.Contains(binding.Name) ? mark : value + 1;
    }

    private void Assignment(AssignmentSyntax assignment)
    {
        bool plain = assignment.Target switch
        {
            NameExpressionSyntax => true,
            MemberExpressionSyntax member => !IsOptionalChain(member),
            IndexExpressionSyntax index => !IsOptionalChain(index),
            _ => false,
        };
        if (!plain || HasShorthand(assignment.Value))
        {
            Execute(assignment, -1, false);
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

                Assign(assignment, into => Write(OpCode.LoadCell, into, cell), value => Write(OpCode.StoreCell, value, cell));
                break;
            case MemberExpressionSyntax member:
                int owner = Operand(member.Target);
                Assign(assignment, into => Write(OpCode.GetMember, into, owner, 0, member.Name), value => Write(OpCode.SetMember, 0, owner, value, member.Name));
                break;
            case IndexExpressionSyntax index:
                int container = Operand(index.Target);
                int key = Operand(index.Index);
                Assign(assignment, into => Write(OpCode.GetIndex, into, container, key), value => Write(OpCode.SetIndex, container, key, value));
                break;
        }

        registers = mark;
        cells = cellMark;
    }

    private void Assign(AssignmentSyntax assignment, Func<int, int> read, Func<int, int> write)
    {
        switch (assignment.Operator)
        {
            case AssignmentOperator.Assign:
                write(Operand(assignment.Value));
                break;
            case AssignmentOperator.CoalesceAssign:
                int current = Allocate();
                read(current);
                int skip = Write(OpCode.JumpIfNotNull, 0, current);
                write(Operand(assignment.Value));
                Aim(skip, Next);
                break;
            default:
                int before = Allocate();
                read(before);
                int operand = Operand(assignment.Value);
                int result = Allocate();
                span = assignment.Span;
                Write(Compound(assignment.Operator), result, before, operand);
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
                Into(assignment.Value, assigned);
                Store(assigned);
                break;
            case AssignmentOperator.CoalesceAssign:
                int skip = Write(OpCode.JumpIfNotNull, 0, local.Slot);
                int fallback = Allocate();
                Into(assignment.Value, fallback);
                Store(fallback);
                Aim(skip, Next);
                break;
            default:
                int operand = Operand(assignment.Value);
                span = assignment.Span;
                if (local.Type is null && local.Kind != VariableKind.Constant)
                {
                    Write(Compound(assignment.Operator), local.Slot, local.Slot, operand);
                    break;
                }

                int result = Allocate();
                Write(Compound(assignment.Operator), result, local.Slot, operand);
                Store(result);
                break;
        }
    }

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

    private void If(IfStatementSyntax statement, int target, bool isResult)
    {
        List<int> ends = [];
        foreach (IfBranchSyntax branch in statement.Branches)
        {
            int skip = Condition(branch.Condition);
            Body(branch.Body, target, isResult);
            ends.Add(Write(OpCode.Jump));
            Aim(skip, Next);
        }

        if (statement.ElseBody is not null)
        {
            Body(statement.ElseBody, target, isResult);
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

    private int Condition(ExpressionSyntax condition)
    {
        int mark = registers;
        int value = Operand(condition);
        int jump = Write(OpCode.JumpIfFalse, 0, value);
        registers = mark;
        return jump;
    }

    private void While(WhileStatementSyntax statement)
    {
        int head = Next;
        int exit = Condition(statement.Condition);
        Write(OpCode.CheckCancellation);
        BytecodeLoop loop = new() { Scopes = scopes, Iterator = -1 };
        loops.Add(loop);
        Body(statement.Body, -1, false);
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

    private void For(ForStatementSyntax statement, string name)
    {
        int mark = registers;
        int iterable = Operand(statement.Iterable);
        int iterator = iterators++;
        maximumIterators = Math.Max(maximumIterators, iterators);
        span = statement.Span;
        Write(OpCode.Iterate, iterator, iterable);
        int item = Allocate();
        int head = Write(OpCode.Next, iterator, item);
        BytecodeLoop loop = new() { Scopes = scopes, Iterator = iterator };
        loops.Add(loop);
        EnterBlock(captured.Contains(name) || Declares(statement.Body.Statements));
        Declare(name, item, VariableKind.Let, null);
        Block(statement.Body.Statements, -1, false);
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
        if (statement.Value is not null && NeedsContext(statement.Value))
        {
            Execute(statement, -1, true);
            return;
        }

        int mark = registers;
        int value;
        if (statement.Value is null)
        {
            value = Allocate();
            Write(OpCode.Null, value);
        }
        else
        {
            value = Operand(statement.Value);
        }

        CloseLoops();
        Write(OpCode.Return, value);
        registers = mark;
    }

    private void CloseLoops()
    {
        for (int index = loops.Count - 1; index >= 0; index--)
        {
            if (loops[index].Iterator >= 0)
            {
                Write(OpCode.Close, loops[index].Iterator);
            }
        }
    }

    private void Break()
    {
        if (loops.Count == 0)
        {
            Write(OpCode.Fail, 0, 0, 0, (Func<string, ScriptException>)(function => ScriptException.ValueError($"'break' is used outside of a loop in {function}")));
            return;
        }

        BytecodeLoop loop = loops[^1];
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

    private void Execute(StatementSyntax statement, int target, bool isResult)
    {
        Capture(statement);
        int mark = registers;
        int result = target >= 0 ? target : Allocate();
        FlowSite site = new() { Statement = statement, IsResult = isResult };
        Write(OpCode.Execute, result, 0, 0, site);
        Land(statement, site, result);
        registers = mark;
    }

    private void Evaluate(ExpressionSyntax expression, int target, TypeSyntax? expected = null)
    {
        Capture(expression);
        FlowSite site = new() { Expression = expression, Expected = expected };
        Write(OpCode.Evaluate, target, 0, 0, site);
        Land(expression, site, target);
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
            CloseLoops();
            Write(OpCode.Return, result);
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

    private bool HasShorthand(ExpressionSyntax expression)
    {
        if (!shorthands.TryGetValue(expression, out bool found))
        {
            found = walker.Descendants(expression).Any(node => node is EnumerationShorthandSyntax);
            shorthands[expression] = found;
        }

        return found;
    }

    // Calls and comparisons find the types of their shorthands themselves; elsewhere the type comes from the position.
    private bool NeedsContext(ExpressionSyntax expression)
        => HasShorthand(expression) && expression is not (CallExpressionSyntax or BinaryExpressionSyntax { Operator: BinaryOperator.Equal or BinaryOperator.NotEqual });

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

    private int Operand(ExpressionSyntax expression)
    {
        switch (expression)
        {
            case GroupExpressionSyntax group when !HasShorthand(group):
                return Operand(group.Inner);
            case NameExpressionSyntax name when Resolve(name.Name) is { IsCell: false } local:
                return local.Slot;
            case ImplicitParameterSyntax when Resolve("_") is { IsCell: false } local:
                return local.Slot;
            default:
                int register = Allocate();
                Into(expression, register);
                return register;
        }
    }

    // The target is never a visible local, so it may be written before the whole expression has been evaluated.
    private void Into(ExpressionSyntax expression, int target)
    {
        int mark = registers;
        if (HasShorthand(expression))
        {
            Evaluate(expression, target);
            return;
        }

        switch (expression)
        {
            case StringLiteralSyntax text when text.Parts.Any(part => part is InterpolationPartSyntax):
                Interpolation(text, target);
                break;
            case CommandLiteralSyntax:
                Evaluate(expression, target);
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
                Into(group.Inner, target);
                break;
            case UnaryExpressionSyntax unary:
                int operand = Operand(unary.Operand);
                span = unary.Span;
                Write(unary.Operator == UnaryOperator.Negate ? OpCode.Negate : OpCode.Not, target, operand);
                break;
            case BinaryExpressionSyntax binary:
                Binary(binary, target);
                break;
            case InlineIfExpressionSyntax conditional:
                int skip = Condition(conditional.Condition);
                Into(conditional.Then, target);
                int end = Write(OpCode.Jump);
                Aim(skip, Next);
                if (conditional.Else is null)
                {
                    Write(OpCode.Null, target);
                }
                else
                {
                    Into(conditional.Else, target);
                }

                Aim(end, Next);
                break;
            case IsExpressionSyntax test:
                Write(OpCode.IsType, target, Operand(test.Operand), 0, test.Type);
                break;
            case LambdaExpressionSyntax lambda:
                Capture(lambda);
                Write(OpCode.Lambda, target, 0, 0, lambda);
                break;
            case ListExpressionSyntax list when !list.Elements.Any(element => element is SpreadSyntax):
                Write(OpCode.NewList, target);
                foreach (ExpressionSyntax element in list.Elements)
                {
                    Write(OpCode.ListAdd, target, Operand(element));
                    registers = mark;
                }

                break;
            case RangeExpressionSyntax range:
                int start = range.Start is null ? -1 : Operand(range.Start);
                int stop = range.End is null ? -1 : Operand(range.End);
                Write(OpCode.Range, target, start, stop, range.IsInclusive);
                break;
            case MemberExpressionSyntax member when !IsOptionalChain(member):
                int owner = Operand(member.Target);
                span = member.Span;
                Write(OpCode.GetMember, target, owner, 0, member.Name);
                break;
            case IndexExpressionSyntax index when !IsOptionalChain(index):
                int container = Operand(index.Target);
                int key = Operand(index.Index);
                span = index.Span;
                Write(OpCode.GetIndex, target, container, key);
                break;
            case CallExpressionSyntax call when !IsOptionalChain(call) && !call.Arguments.Any(argument => argument.Value is SpreadSyntax):
                Call(call, target);
                break;
            default:
                Evaluate(expression, target);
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

    private void Binary(BinaryExpressionSyntax binary, int target)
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
                Into(binary.Left, target);
                int skip = Write(OpCode.JumpIfNotNull, 0, target);
                Into(binary.Right, target);
                Aim(skip, Next);
                break;
            case BinaryOperator.Pipe:
                Evaluate(binary, target);
                break;
            default:
                int left = Operand(binary.Left);
                int right = Operand(binary.Right);
                if (binary.Operator is not (BinaryOperator.Equal or BinaryOperator.NotEqual))
                {
                    span = binary.Span;
                }

                Write(Operation(binary.Operator), target, left, right);
                break;
        }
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

    private string Describe(ExpressionSyntax callee)
        => callee switch
        {
            NameExpressionSyntax name => name.Name,
            MemberExpressionSyntax member => $"{Describe(member.Target)}.{member.Name}",
            _ => "value",
        };

    private void Call(CallExpressionSyntax call, int target)
    {
        int callee;
        int member = -1;
        if (call.Callee is MemberExpressionSyntax access)
        {
            callee = Operand(access.Target);
            member = Allocate();
            span = access.Span;
            Write(OpCode.PrepareMethod, member, callee, 0, access.Name);
        }
        else
        {
            callee = Operand(call.Callee);
            Write(OpCode.CheckCallable, 0, callee, 0, Describe(call.Callee));
        }

        int first = registers;
        List<string?> names = [];
        foreach (ArgumentSyntax argument in call.Arguments)
        {
            int register = Allocate();
            if (IsImplicitLambda(argument.Value))
            {
                Capture(argument.Value);
                Write(OpCode.ImplicitLambda, register, 0, 0, argument.Value);
            }
            else
            {
                Into(argument.Value, register);
            }

            registers = register + 1;
            names.Add(argument.Name);
        }

        span = call.Span;
        CallSite site = new()
        {
            Count = names.Count,
            Names = names.Any(name => name is not null) ? names : null,
            Name = call.Callee is MemberExpressionSyntax method ? method.Name : Describe(call.Callee),
            Member = member,
        };
        Write(member < 0 ? OpCode.Call : OpCode.CallMethod, target, callee, first, site);
    }
}
