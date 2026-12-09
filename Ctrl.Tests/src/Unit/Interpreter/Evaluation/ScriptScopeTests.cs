namespace Markwardt.ControlScript.Tests;

public sealed class ScriptScopeTests
{
    [Fact]
    public void ScopesResolveNamesOutwardAndShadow()
    {
        ScriptScope outer = new();
        outer.Declare("a", new IntegerValue(1));
        IScriptScope inner = outer.CreateChild();
        inner.Declare("b", new IntegerValue(2));
        inner.Declare("a", new IntegerValue(9));

        Assert.Equal("9", inner.Find("a")!.Read().Describe());
        Assert.Equal("1", outer.Find("a")!.Read().Describe());
        Assert.Null(outer.Find("b"));
        Assert.Null(inner.FindLocal("c"));
        Assert.Same(outer, inner.Parent);
        Assert.Equal(["b", "a", "a"], inner.VisibleNames);
        Assert.Single(outer.Variables);
    }

    [Fact]
    public void ADuplicateDeclarationInOneScopeIsAReferenceError()
    {
        ScriptScope scope = new();
        scope.Declare("a", new IntegerValue(1));

        ScriptException exception = Assert.Throws<ScriptException>(() => scope.Declare("a", new IntegerValue(2)));

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
    }

    [Fact]
    public void VariablesEnforceTheirKind()
    {
        Variable constant = new("c", VariableKind.Constant);
        constant.Initialize(new IntegerValue(1));
        Variable definition = new("d", VariableKind.Definition);
        Variable derive = new("e", VariableKind.Derive);
        Variable imported = new("i", VariableKind.Import) { Target = constant };
        Variable mutable = new("m", VariableKind.Let, ScriptType.FromName("Integer"));
        mutable.Initialize(new IntegerValue(1));

        Assert.Throws<ScriptException>(() => constant.Assign(new IntegerValue(2)));
        Assert.Throws<ScriptException>(() => definition.Assign(new IntegerValue(2)));
        Assert.Throws<ScriptException>(() => derive.Assign(new IntegerValue(2)));
        Assert.Throws<ScriptException>(() => imported.Assign(new IntegerValue(2)));
        Assert.Throws<ScriptException>(() => mutable.Assign(new StringValue("x")));
        mutable.Assign(new IntegerValue(5));
        Assert.Equal("5", mutable.Read().Describe());
        Assert.Equal("1", imported.Read().Describe());
        Assert.True(imported.IsInitialized);
    }

    [Fact]
    public void AnUninitializedVariableCannotBeRead()
    {
        Variable hoisted = new("x", VariableKind.Let);

        ScriptException exception = Assert.Throws<ScriptException>(() => hoisted.Read());

        Assert.False(hoisted.IsInitialized);
        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
        hoisted.Initialize(NullValue.Instance);
        Assert.True(hoisted.IsInitialized);
    }

    [Fact]
    public void StateVariablesReadAndWriteThroughTheirCell()
    {
        FakeReactiveFactory reactive = new();
        Variable state = new("count", VariableKind.State, ScriptType.FromName("Integer"));

        state.Attach(reactive.CreateState("count", new IntegerValue(1)));
        state.Assign(new IntegerValue(4));

        Assert.True(state.IsInitialized);
        Assert.Equal("4", state.Read().Describe());
        Assert.Equal(["4"], reactive.AssignmentsOf("count").Select(value => value.Describe()));
        Assert.Throws<ScriptException>(() => state.Assign(new StringValue("x")));
    }

    [Fact]
    public async Task TheCallStackKeepsAFramePerAsynchronousFlow()
    {
        CallStack stack = new();
        ExecutionFrame frame = new("f", null, null, CancellationToken.None);
        stack.Current = frame;

        ExecutionFrame? seen = await Task.Run(() => stack.Current);

        Assert.Same(frame, seen);
        Assert.Equal(1, frame.Depth);
        Assert.Equal("f", frame.Describe());
        frame.Current = new SourceSpan { File = "x.ctrl", Start = new SourceLocation { Line = 2, Column = 3, Offset = 0 }, End = new SourceLocation { Line = 2, Column = 4, Offset = 1 } };
        Assert.Equal("f (x.ctrl:2:3)", frame.Describe());
        Assert.Equal(2, new ExecutionFrame("g", frame, null, CancellationToken.None).Depth);
    }

    [Fact]
    public void FlowDescribesHowStatementsEnd()
    {
        Assert.True(Flow.None.IsNormal);
        Assert.False(new Flow(FlowKind.Break, NullValue.Instance).IsNormal);
        Assert.Equal("3", Flow.Of(new IntegerValue(3)).Value.Describe());
        Assert.Equal(FlowKind.Return, new FlowSignalException(new Flow(FlowKind.Return, NullValue.Instance)).Flow.Kind);
    }

    [Fact]
    public void TheFakeReactiveFactoryComputesDerivedValuesOnEveryRead()
    {
        FakeReactiveFactory reactive = new();
        int calls = 0;
        IDerivedCell cell = reactive.CreateDerived("d", () => new IntegerValue(++calls));

        Assert.Equal("1", cell.Value.Describe());
        Assert.Equal("2", cell.Value.Describe());
        Assert.Equal("d", cell.Name);
    }

    [Fact]
    public void AssigningAHoistedVariableBeforeItsDeclarationIsAReferenceError()
    {
        Variable hoisted = new("x", VariableKind.Let);

        ScriptException exception = Assert.Throws<ScriptException>(() => hoisted.Assign(new IntegerValue(1)));

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
        Assert.False(hoisted.IsInitialized);
    }
}
