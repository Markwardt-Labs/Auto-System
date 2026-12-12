namespace Markwardt.ControlScript;

internal sealed partial class BytecodeEmitter
{
    /// <summary>
    /// Compiles a <c>try</c>: an error in the body goes to the <c>catch</c>, and the <c>finally</c> body is written out at every place the statement can be left.
    /// </summary>
    /// <param name="statement">The statement.</param>
    /// <param name="target">The register for the value of the statement, or -1 when it is not used.</param>
    /// <param name="expected">Where the type the value is expected to have comes from, or <see langword="null" />.</param>
    private void Try(TryStatementSyntax statement, int target, Expectation? expected)
    {
        if (statement.Catch is null && statement.Finally is null)
        {
            Body(statement.Body, target, expected);
            return;
        }

        int scopeSlot = HiddenSlot();
        int errorSlot = HiddenSlot();
        int iteratorBase = iterators;
        Write(OpCode.SaveScope, scopeSlot);
        BytecodeTry frame = new() { Order = nesting++, Finally = statement.Finally, BlockDepth = blocks.Count };
        tries.Add(frame);
        int bodyStart = Next;
        Body(statement.Body, target, expected);
        int bodyEnd = Next;
        tries.Remove(frame);
        FinallyCopy(frame);
        List<int> ends = [Write(OpCode.Jump)];
        int catchTarget = -1;
        int catchStart = -1;
        int catchEnd = -1;
        if (statement.Catch is { } handler)
        {
            catchTarget = Next;
            tries.Add(frame);
            bool scoped = handler.VariableName is not null && IsCaptured(handler.VariableName);
            EnterBlock(scoped);
            if (handler.VariableName is not null)
            {
                int error = Allocate();
                Write(OpCode.CatchError, error, errorSlot);
                Declare(handler.VariableName, error, VariableKind.Let, null);
            }

            catchStart = Next;
            Body(handler.Body, target, expected);
            catchEnd = Next;
            LeaveBlock();
            tries.Remove(frame);
            FinallyCopy(frame);
            ends.Add(Write(OpCode.Jump));
        }

        int finallyTarget = -1;
        if (statement.Finally is not null)
        {
            finallyTarget = Next;
            FinallyCopy(frame);
            Write(OpCode.Rethrow, errorSlot);
        }

        foreach (int end in ends)
        {
            Aim(end, Next);
        }

        regions.Add(new TryRegion { Ranges = Protected(bodyStart, bodyEnd, frame), CatchTarget = catchTarget, FinallyTarget = finallyTarget, ScopeSlot = scopeSlot, ErrorSlot = errorSlot, IteratorBase = iteratorBase });
        if (catchTarget >= 0 && finallyTarget >= 0)
        {
            regions.Add(new TryRegion { Ranges = Protected(catchStart, catchEnd, frame), CatchTarget = -1, FinallyTarget = finallyTarget, ScopeSlot = scopeSlot, ErrorSlot = errorSlot, IteratorBase = iteratorBase });
        }

        iterators -= 2;
    }

    private int HiddenSlot()
    {
        int slot = iterators++;
        maximumIterators = Math.Max(maximumIterators, iterators);
        return slot;
    }

    private List<(int Start, int End)> Protected(int start, int end, BytecodeTry frame)
    {
        List<(int Start, int End)> ranges = [];
        int from = start;
        foreach ((int gapStart, int gapEnd) in frame.Gaps.Where(gap => gap.Start >= start && gap.End <= end).OrderBy(gap => gap.Start))
        {
            if (gapStart > from)
            {
                ranges.Add((from, gapStart));
            }

            from = Math.Max(from, gapEnd);
        }

        if (end > from)
        {
            ranges.Add((from, end));
        }

        return ranges;
    }

    /// <summary>
    /// Runs what is open inside a point of the code on the way out of it: the <c>finally</c> bodies of the <c>try</c> statements, and the iterators of <c>for</c> loops when asked, innermost first.
    /// </summary>
    /// <param name="above">The order of the loop being left to, or -1 to leave the function.</param>
    /// <param name="closeLoops">Whether to close the iterators of the loops passed.</param>
    private void RunExits(int above, bool closeLoops)
    {
        List<(int Order, BytecodeLoop? Loop, BytecodeTry? Frame)> open = [];
        if (closeLoops)
        {
            open.AddRange(loops.Where(loop => loop.Order > above && loop.Iterator >= 0).Select(loop => (loop.Order, (BytecodeLoop?)loop, (BytecodeTry?)null)));
        }

        open.AddRange(tries.Where(frame => frame.Order > above && frame.Finally is not null).Select(frame => (frame.Order, (BytecodeLoop?)null, (BytecodeTry?)frame)));
        foreach ((int _, BytecodeLoop? loop, BytecodeTry? frame) in open.OrderByDescending(entry => entry.Order))
        {
            if (loop is not null)
            {
                Write(OpCode.Close, loop.Iterator);
            }
            else
            {
                FinallyCopy(frame!);
            }
        }
    }

    // Written out where it is needed, seeing only the names visible where the statement is and none of the try statements that hold it, since an error in it belongs to whatever is outside.
    private void FinallyCopy(BytecodeTry frame)
    {
        if (frame.Finally is null)
        {
            return;
        }

        List<BytecodeBlock> hiddenBlocks = blocks.GetRange(frame.BlockDepth, blocks.Count - frame.BlockDepth);
        blocks.RemoveRange(frame.BlockDepth, hiddenBlocks.Count);
        List<BytecodeTry> hiddenTries = tries.Where(open => open.Order >= frame.Order).ToList();
        tries.RemoveAll(open => open.Order >= frame.Order);
        int start = Next;

        // A return, break or continue in a finally body ends that body and nothing more.
        BytecodeLoop body = new() { Scopes = scopes, Iterator = -1, Order = nesting++ };
        loops.Add(body);
        finallyBodies.Add(body);
        Body(frame.Finally, -1, null);
        finallyBodies.Remove(body);
        loops.Remove(body);
        foreach (int jump in body.Breaks.Concat(body.Continues))
        {
            Aim(jump, Next);
        }

        int end = Next;
        tries.AddRange(hiddenTries);
        blocks.AddRange(hiddenBlocks);
        frame.Gaps.Add((start, end));
        foreach (BytecodeTry inner in tries.Where(open => open.Order > frame.Order))
        {
            inner.Gaps.Add((start, end));
        }
    }
}
