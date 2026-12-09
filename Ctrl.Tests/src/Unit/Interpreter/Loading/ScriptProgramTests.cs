namespace Markwardt.ControlScript.Tests;

public sealed class ScriptProgramTests
{
    private readonly ScriptHarness harness = new();

    private readonly string everything = """
        application
          Name: "Demo"
          Description: "Does things"
          Singleton: true
          KeepAlive: false
          Callable: true
          Permissions: [.Shell, Permission.Network]
          StorePaths: ["settings/"]
          Paths: ["~/Documents"]
          MaximumMemory: 1048576

        /// The main window.
        window MainWindow
          Title: "Main"
          Text "Hello"

        window Editor(path: String = "x") hidden
          Title: "Editing {path}"

        component Card(title: String)
          Column
            Text(title)

        private component Hidden
          Text "h"

        style Primary
          Background: #ffffff

        style for Button
          CornerRadius: 6

        theme Ocean extends Dark
          Accent: #06b6d4

        timer Tick every 1Second => Print("tick")

        service Watcher restart 2Seconds
          Print("watch")

        tray StatusIcon
          Tooltip: "Media"

        test AddingWorks
          Assert(true)

        on Start
          Print("start")

        on Message(value) => Print(value)

        state count = 0
        derive doubled = count * 2
        effect => Print(doubled)

        function Helper() => 1
        record Box
          A: Integer
        enumeration Shade
          Light
        """;

    private async Task<IScriptProgram> Load()
    {
        harness.Source.Add("/app/Everything.ctrl", everything + "\n");
        return await harness.Load("/app/Everything.ctrl");
    }

    [Fact]
    public async Task EveryEntityKindBecomesADefinitionHoldingItsSyntax()
    {
        IScriptProgram program = await Load();

        IReadOnlyList<Definition> definitions = program.Entry.Definitions;

        Assert.Equal("The main window.", program.Entry.FindDefinition<WindowDefinition>("MainWindow")!.Documentation);
        Assert.True(program.Entry.FindDefinition<WindowDefinition>("Editor")!.Syntax.IsHidden);
        Assert.Equal(["path"], program.Entry.FindDefinition<WindowDefinition>("Editor")!.Syntax.Parameters.Select(parameter => parameter.Name));
        Assert.Equal(["title"], program.Entry.FindDefinition<ComponentDefinition>("Card")!.Syntax.Parameters.Select(parameter => parameter.Name));
        Assert.True(program.Entry.FindDefinition<ComponentDefinition>("Hidden")!.IsPrivate);
        Assert.Equal("Primary", program.Entry.FindDefinition<StyleDefinition>("Primary")!.Name);
        Assert.Contains(definitions.OfType<StyleDefinition>(), style => style.Syntax.ForWidget == "Button" && style.Name.Length == 0);
        Assert.Equal("Dark", program.Entry.FindDefinition<ThemeDefinition>("Ocean")!.Syntax.Extends);
        Assert.Equal(TimerMode.Every, program.Entry.FindDefinition<TimerDefinition>("Tick")!.Syntax.Mode);
        Assert.True(program.Entry.FindDefinition<ServiceDefinition>("Watcher")!.Syntax.HasRestart);
        Assert.Single(program.Entry.FindDefinition<TrayDefinition>("StatusIcon")!.Syntax.Items);
        Assert.Equal("AddingWorks", program.Entry.FindDefinition<TestDefinition>("AddingWorks")!.Syntax.Name);
        Assert.Equal(["Start", "Message"], definitions.OfType<HandlerDefinition>().Select(handler => handler.Name));
        Assert.Single(definitions.OfType<EffectDefinition>());
        Assert.Equal("count", program.Entry.FindDefinition<StateDefinition>("count")!.Variable.Name);
        Assert.Equal("doubled", program.Entry.FindDefinition<DeriveDefinition>("doubled")!.Variable.Name);
        Assert.NotNull(program.Entry.FindDefinition<FunctionDefinition>("Helper"));
        Assert.NotNull(program.Entry.FindDefinition<RecordDefinition>("Box"));
        Assert.NotNull(program.Entry.FindDefinition<EnumerationDefinition>("Shade"));
        Assert.All(definitions, definition => Assert.Equal("/app/Everything.ctrl", definition.ModulePath));
        Assert.All(definitions, definition => Assert.Same(program.Entry.Scope, definition.Scope));
    }

    [Fact]
    public async Task EntityNamesResolveToEntityValuesAndPrivateOnesAreNotExported()
    {
        IScriptProgram program = await Load();

        EntityValue window = (EntityValue)program.Entry.Scope.FindLocal("MainWindow")!.Read();
        EntityValue timer = (EntityValue)program.Entry.Scope.FindLocal("Tick")!.Read();

        Assert.Equal("Window", window.TypeName);
        Assert.Equal("Timer", timer.TypeName);
        Assert.Same(program.Entry.FindDefinition<WindowDefinition>("MainWindow"), window.Definition);
        Assert.NotNull(program.Entry.FindExport("Card"));
        Assert.Null(program.Entry.FindExport("Hidden"));
        Assert.NotNull(program.Entry.Scope.FindLocal("Hidden"));
        Assert.Equal("<Window MainWindow>", window.Describe());
    }

    [Fact]
    public async Task EntityMembersAreAnErrorUntilTheRuntimeAttachesThem()
    {
        IScriptProgram program = await Load();
        await program.Initialize();
        harness.Source.Add("/app/Use.ctrl", "function Stop() => Tick.Stop()\nfunction Running() => Tick.IsRunning\n" + everything);
        IScriptProgram user = await harness.Load("/app/Use.ctrl");
        await user.Initialize();

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await user.CallFunction("Stop", CallArguments.Empty));
        EntityValue tick = (EntityValue)user.Entry.Scope.FindLocal("Tick")!.Read();
        Mock<IEntityMembers> members = new();
        members.Setup(member => member.GetMember("IsRunning")).Returns(BooleanValue.True);
        tick.Members = members.Object;

        Assert.Equal("UnsupportedError", exception.Error.Kind.Name);
        Assert.Equal("true", (await user.CallFunction("Running", CallArguments.Empty)).Describe());
    }

    [Fact]
    public async Task ApplicationMetadataIsEvaluatedAtInitialization()
    {
        IScriptProgram program = await Load();

        Assert.Null(program.Application);
        await program.Initialize();

        ApplicationDefinition application = program.Application!;
        Assert.Equal("Demo", application.DisplayName);
        Assert.Equal("Does things", application.Description);
        Assert.True(application.Singleton);
        Assert.False(application.KeepAlive);
        Assert.True(application.Callable);
        Assert.False(application.SharedStorage);
        Assert.Equal(["Permission.Shell", "Permission.Network"], application.Permissions!.Select(permission => permission.Describe()));
        Assert.Equal(["settings/"], application.StorePaths);
        Assert.Equal(["~/Documents"], application.Paths);
        Assert.Equal(1048576, application.MaximumMemory);
        Assert.Equal(9, application.Values.Count);
        Assert.Equal("/app/Everything.ctrl", application.ModulePath);
    }

    [Fact]
    public async Task AnAbsentApplicationLeavesTheMetadataNullAndPermissionsAbsent()
    {
        IScriptProgram program = await harness.LoadText("function Main() => 1\n");

        Assert.Null(program.Application);
    }

    [Fact]
    public async Task ApplicationPropertiesMayUseHoistedFunctionsAndLiterals()
    {
        harness.Source.Add("/app/Main.ctrl", "application\n  Name: Title()\nfunction Title() => \"Computed\"\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        await program.Initialize();

        Assert.Equal("Computed", program.Application!.DisplayName);
        Assert.Null(program.Application.Permissions);
    }

    [Fact]
    public async Task TopLevelStatesAreCreatedThroughTheReactiveFactory()
    {
        IScriptProgram program = await harness.LoadText("state count = 5\nstate names: List<String> = []\nstate ratio: Float = 1\nstate mode: String? = null\n");

        Assert.Equal("5", harness.Reactive.States["count"].Value.Describe());
        Assert.Equal("[]", harness.Reactive.States["names"].Value.Describe());
        Assert.Equal("1.0", harness.Reactive.States["ratio"].Value.Describe());
        Assert.Equal("null", harness.Reactive.States["mode"].Value.Describe());
        Assert.NotNull(program.Entry.FindDefinition<StateDefinition>("count")!.Variable.State);
    }

    [Fact]
    public async Task AssigningAStateGoesThroughItsCellAndIsTypeChecked()
    {
        IScriptProgram program = await harness.LoadText("state count: Integer = 0\nfunction Add()\n  count += 2\n  count = count + 1\n  count\nfunction Bad()\n  count = \"x\"\n");

        ScriptValue result = await program.CallFunction("Add", CallArguments.Empty);
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.CallFunction("Bad", CallArguments.Empty));

        Assert.Equal("3", result.Describe());
        Assert.Equal(["2", "3"], harness.Reactive.AssignmentsOf("count").Select(value => value.Describe()));
        Assert.Equal("TypeError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task AStateAnnotationIsCheckedAtDeclaration()
    {
        harness.Source.Add("/app/Main.ctrl", "state count: Integer = \"x\"\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.Initialize());

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("state 'count'", exception.Message);
    }

    [Fact]
    public async Task StatesCanBeInitializedFromABlock()
    {
        await harness.LoadText("state total =\n  let a = 2\n  a * 5\n");

        Assert.Equal("10", harness.Reactive.States["total"].Value.Describe());
    }

    [Fact]
    public async Task DeriveCreatesADerivedCellThatReadsStates()
    {
        IScriptProgram program = await harness.LoadText("state count = 2\nderive doubled = count * 2\nfunction Read() => doubled\nfunction Bump()\n  count += 1\n");

        Assert.Equal("4", (await program.CallFunction("Read", CallArguments.Empty)).Describe());
        await program.CallFunction("Bump", CallArguments.Empty);
        Assert.Equal("6", (await program.CallFunction("Read", CallArguments.Empty)).Describe());
        Assert.NotNull(program.Entry.FindDefinition<DeriveDefinition>("doubled")!.Variable.Derived);
    }

    [Fact]
    public async Task AssigningADerivedValueIsAReferenceError()
    {
        IScriptProgram program = await harness.LoadText("state count = 2\nderive doubled = count * 2\nfunction Bad()\n  doubled = 1\n");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.CallFunction("Bad", CallArguments.Empty));

        Assert.Equal("ReferenceError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task ADerivedValueThatSuspendsIsAValueError()
    {
        IScriptProgram program = await harness.LoadText("derive slow = Suspend()\nfunction Suspend()\n  1\nfunction Read() => slow\n");
        TaskCompletionSource gate = new();
        harness.Clock.Setup(clock => clock.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(new ValueTask(gate.Task));
        IScriptProgram sleeper = await harness.LoadText("derive slow = Wait()\nfunction Wait()\n  Time.Sleep(1Second)\n  1\nfunction Read() => slow\n");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await sleeper.CallFunction("Read", CallArguments.Empty));
        gate.SetResult();

        Assert.Equal("ValueError", exception.Error.Kind.Name);
        Assert.Equal("1", (await program.CallFunction("Read", CallArguments.Empty)).Describe());
    }

    [Fact]
    public async Task TopLevelEffectsAreCreatedAfterAllTopLevelCodeHasRun()
    {
        IScriptProgram program = await harness.LoadText("effect => Print(\"effect sees {total}\")\nstate total = 1\nPrint(\"initialized\")\n");

        Assert.Equal(["initialized", "effect sees 1"], harness.Printed);
        Assert.Single(harness.Reactive.EffectNames);

        program.Dispose();

        Assert.Equal(1, harness.Reactive.DisposedEffects);
    }

    [Fact]
    public async Task InitializeRunsOnce()
    {
        harness.Source.Add("/app/Main.ctrl", "Print(\"once\")\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        await program.Initialize();
        await program.Initialize();

        Assert.True(program.IsInitialized);
        Assert.Equal(["once"], harness.Printed);
    }

    [Fact]
    public async Task ErrorsDuringInitializationCarryTheModuleInTheStackTrace()
    {
        harness.Source.Add("/app/Main.ctrl", "\nconstant bad = 1 / 0\n");
        IScriptProgram program = await harness.Load("/app/Main.ctrl");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.Initialize());

        Assert.Equal("ArithmeticError", exception.Error.Kind.Name);
        Assert.StartsWith("module Main.ctrl (/app/Main.ctrl:2:", exception.Error.StackTrace.Items[0].ToText());
    }

    [Fact]
    public async Task FunctionsCanBeFoundAndCalledByName()
    {
        IScriptProgram program = await harness.LoadText("function Greet(name) => \"Hi {name}\"\nconstant notAFunction = 1\n");

        Assert.NotNull(program.FindFunction("Greet"));
        Assert.Null(program.FindFunction("Missing"));
        Assert.Null(program.FindFunction("notAFunction"));
        Assert.Equal("\"Hi Ada\"", (await program.CallFunction("Greet", CallArguments.Of("Ada"))).Describe());
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.CallFunction("Gret", CallArguments.Empty));
        Assert.Contains("Greet", exception.Message);
    }

    [Fact]
    public async Task LaterLayersEvaluateBodiesInTheScopeOfADefinition()
    {
        IScriptProgram program = await harness.LoadText("let counter = 10\nfunction Helper(x) => x + 1\ntimer Tick every 1Second\n  counter += Helper(1)\n");
        TimerDefinition tick = program.Entry.FindDefinition<TimerDefinition>("Tick")!;

        await program.Evaluator.Run(tick.Syntax.Body, tick.Scope, "timer Tick");
        ScriptValue interval = await program.Evaluator.Evaluate(tick.Syntax.Interval, tick.Scope);
        ScriptValue value = await program.Evaluator.Evaluate(new NameExpressionSyntax { Name = "counter", Span = tick.Span }, tick.Scope);

        Assert.Equal("1Second", interval.Describe());
        Assert.Equal("12", value.Describe());
    }

    [Fact]
    public async Task HandlersBecomeCallablesWithTheirParametersAndAChildScope()
    {
        IScriptProgram program = await harness.LoadText("let total = 0\non Message(value, extra = 1)\n  total += value + extra\n  Print(\"got {value}\")\n");
        HandlerDefinition handler = program.Definitions.OfType<HandlerDefinition>().Single();

        ScriptFunction callable = program.Evaluator.CreateHandler("on Message", handler.Syntax.Parameters, handler.Syntax.Body, handler.Scope);
        await callable.Invoke(CallArguments.Of(5));

        Assert.Equal(["got 5"], harness.Printed);
        Assert.Equal("6", (await program.Evaluator.Evaluate(new NameExpressionSyntax { Name = "total", Span = handler.Span }, handler.Scope)).Describe());
    }

    [Fact]
    public async Task StatesCanBeDeclaredInOtherScopesThroughTheEvaluator()
    {
        IScriptProgram program = await harness.LoadText("function Main() => 1\n");
        IScriptScope windowScope = program.Entry.Scope.CreateChild();
        ParseResult parsed = new ISourceParser.Factory().Create().Parse(new SourceText("/app/Window.ctrl", "state draft: String = \"\"\nderive length = draft.Length\n"), ParseMode.Statements);
        List<StatementSyntax> statements = [.. ((ModuleSyntax)parsed.Tree).Statements];

        Variable draft = await program.Evaluator.DeclareState((StateDeclarationSyntax)statements[0], windowScope);
        Variable length = program.Evaluator.DeclareDerive((DeriveDeclarationSyntax)statements[1], windowScope);

        Assert.Equal("", draft.Read().ToText());
        Assert.Equal("0", length.Read().Describe());
        draft.Assign(new StringValue("abc"));
        Assert.Equal("3", length.Read().Describe());
        Assert.Throws<ScriptException>(() => draft.Assign(new IntegerValue(1)));
    }

    [Fact]
    public async Task EvaluatingSynchronouslyRejectsSuspendingCode()
    {
        IScriptProgram program = await harness.LoadText("function Wait()\n  Time.Sleep(1Second)\n  1\n");
        TaskCompletionSource gate = new();
        harness.Clock.Setup(clock => clock.Sleep(It.IsAny<TimeSpan>(), It.IsAny<CancellationToken>())).Returns(new ValueTask(gate.Task));
        ExpressionSyntax call = new CallExpressionSyntax { Callee = new NameExpressionSyntax { Name = "Wait", Span = default }, Arguments = [], Span = default };

        ScriptException exception = Assert.Throws<ScriptException>(() => program.Evaluator.EvaluateSynchronously(call, program.Entry.Scope));
        gate.SetResult();

        Assert.Equal("ValueError", exception.Error.Kind.Name);
        Assert.Equal("3", program.Evaluator.EvaluateSynchronously(new BinaryExpressionSyntax { Operator = BinaryOperator.Add, Left = new IntegerLiteralSyntax { Value = 1, Span = default }, Right = new IntegerLiteralSyntax { Value = 2, Span = default }, Span = default }, program.Entry.Scope).Describe());
    }

    [Fact]
    public async Task TheCallStackFlowsThroughBuiltInCallbacks()
    {
        IScriptProgram program = await harness.LoadText("function Fail(x)\n  throw \"boom\"\nfunction Main() => [1].Select(Fail)\n");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.CallFunction("Main", CallArguments.Empty));

        List<string> frames = [.. exception.Error.StackTrace.Items.Select(frame => frame.ToText().Split(' ')[0])];
        Assert.Equal(["Fail", "Main"], frames);
    }
}
