namespace Markwardt.ControlScript.Tests;

public sealed class ScriptErrorTests
{
    private readonly ScriptHarness harness = new();

    [Fact]
    public async Task TryYieldsItsLastExpressionWhenNothingIsThrown()
        => Assert.Equal("3", await harness.Eval("Attempt()", "function Attempt()\n  try\n    1\n    3\n  catch failure\n    -1"));

    [Fact]
    public async Task CatchYieldsItsValueWhenItRan()
        => Assert.Equal("\"caught Cannot\"", await harness.Eval("Attempt()", "function Attempt()\n  try\n    1 + \"x\"\n  catch failure\n    \"caught \" + failure.Message.Split(\" \").First()"));

    [Fact]
    public async Task FinallyRunsAfterTheTryAndAfterTheCatch()
    {
        await harness.Run("try\n  Print(\"try\")\ncatch failure\n  Print(\"catch\")\nfinally\n  Print(\"finally\")\ntry\n  throw \"x\"\ncatch failure\n  Print(\"catch\")\nfinally\n  Print(\"finally\")");

        Assert.Equal(["try", "finally", "catch", "finally"], harness.Printed);
    }

    [Fact]
    public async Task FinallyRunsWhenTheErrorIsNotCaught()
    {
        await Assert.ThrowsAsync<ScriptException>(async () => await harness.Run("try\n  throw \"boom\"\nfinally\n  Print(\"cleanup\")"));

        Assert.Equal(["cleanup"], harness.Printed);
    }

    [Fact]
    public async Task FinallyRunsOnReturn()
    {
        await harness.Run("Early()", "function Early()\n  try\n    return 1\n  finally\n    Print(\"done\")");

        Assert.Equal(["done"], harness.Printed);
    }

    [Fact]
    public async Task ACatchWithoutAVariableIsAllowed()
        => Assert.Equal("\"recovered\"", await harness.Eval("Attempt()", "function Attempt()\n  try\n    throw \"x\"\n  catch\n    \"recovered\""));

    [Fact]
    public async Task ThrowingANonErrorWrapsItAsAUserError()
    {
        string body = "try\n  throw \"Plain text\"\ncatch failure\n  [failure.Kind, failure.Data, failure.Message]";

        Assert.Equal("[ErrorKind.UserError, \"Plain text\", \"Plain text\"]", await harness.Eval(body));
    }

    [Fact]
    public async Task AnyValueCanBeThrown()
        => Assert.Equal("Map(code: 7)", await harness.Eval("try\n  throw Map(code: 7)\ncatch failure\n  failure.Data"));

    [Fact]
    public async Task BuiltInErrorsCarryTheirKindMessageAndNoData()
    {
        string body = "try\n  [][3]\ncatch failure\n  [failure.Kind == ErrorKind.IndexError, failure.Data]";

        Assert.Equal("[true, null]", await harness.Eval(body));
    }

    [Fact]
    public async Task ScriptsDefineTheirOwnErrorKinds()
    {
        string declarations = "enumeration SettingsProblem\n  MissingKey";
        string body = "try\n  throw Error(SettingsProblem.MissingKey, \"Missing key\", Map(key: \"Theme\"))\ncatch failure\n  [failure.Kind == SettingsProblem.MissingKey, failure.Message, failure.Data.key]";

        Assert.Equal("[true, \"Missing key\", \"Theme\"]", await harness.Eval(body, declarations));
    }

    [Fact]
    public async Task RethrowingKeepsTheOriginalError()
    {
        ScriptException exception = await harness.Fails("try\n  [][1]\ncatch failure\n  throw failure");

        Assert.Equal("IndexError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task ANestedTryCatchesInnerErrorsFirst()
        => Assert.Equal("[\"inner\"]", await harness.Eval("let log = []\ntry\n  try\n    throw \"a\"\n  catch failure\n    log.Add(\"inner\")\ncatch failure\n  log.Add(\"outer\")\nlog"));

    [Fact]
    public async Task ACatchBlockCanAssignEnclosingVariables()
        => Assert.Equal("1", await harness.Eval("let n = 0\ntry\n  throw 1\ncatch failure\n  n = failure.Data\nn"));

    [Fact]
    public async Task StackTracesNameFunctionsAndLocations()
    {
        string declarations = "function Inner()\n  throw \"deep\"\nfunction Outer()\n  Inner()";
        IScriptProgram program = await harness.LoadText(declarations + "\nfunction Main()\n  Outer()\n");

        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await program.CallFunction("Main", CallArguments.Empty));

        List<string> frames = [.. exception.Error.StackTrace.Items.Select(frame => frame.ToText())];
        Assert.Equal(3, frames.Count);
        Assert.StartsWith("Inner (/app/Main.ctrl:2:", frames[0]);
        Assert.StartsWith("Outer (/app/Main.ctrl:4:", frames[1]);
        Assert.StartsWith("Main (/app/Main.ctrl:6:", frames[2]);
    }

    [Fact]
    public async Task StackTracesAreFilledForRuntimeErrorsToo()
    {
        ScriptException exception = await harness.Fails("Fail()", "function Fail()\n  1 / 0");

        Assert.Equal("ArithmeticError", exception.Error.Kind.Name);
        Assert.StartsWith("Fail (", exception.Error.StackTrace.Items[0].ToText());
    }

    [Fact]
    public async Task ACaughtErrorKeepsItsStackTrace()
        => Assert.Equal("true", await harness.Eval("try\n  Fail()\ncatch failure\n  failure.StackTrace.Length >= 2", "function Fail()\n  throw \"x\""));

    [Fact]
    public async Task InfiniteRecursionThrowsAStackError()
    {
        ScriptException exception = await harness.Fails("Loop(0)", "function Loop(n) => Loop(n + 1)");

        Assert.Equal("StackError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task RecursionBelowTheLimitWorks()
        => Assert.Equal("5050", await harness.Eval("Sum(100)", "function Sum(n) => if n == 0 then 0 else n + Sum(n - 1)"));

    [Fact]
    public async Task ATryInsideADeeplyRecursiveCallStillCatchesTheStackError()
        => Assert.Equal("\"recovered\"", await harness.Eval("Safe()", "function Deep(n) => Deep(n + 1)\nfunction Safe()\n  try\n    Deep(0)\n  catch failure\n    \"recovered\""));

    [Fact]
    public async Task AssertFunctionsThrowAssertionErrors()
    {
        Assert.Equal("AssertionError", await harness.FailureKind("Assert(false)"));
        Assert.Equal("AssertionError", await harness.FailureKind("AssertEqual(1, 2)"));
        Assert.Equal("null", await harness.Eval("AssertEqual([1, 2], [1, 2])"));
    }

    [Fact]
    public async Task AssertThrowsChecksTheKindOfTheError()
    {
        Assert.Equal("\"fine\"", await harness.Eval("AssertThrows(ErrorKind.IndexError, () => [][1])\n\"fine\""));
        Assert.Equal("AssertionError", await harness.FailureKind("AssertThrows(ErrorKind.TypeError, () => [][1])"));
    }

    [Fact]
    public async Task CancellationSurfacesAsACancelledErrorThatScriptsCanCatch()
    {
        IScriptProgram program = await harness.LoadText("function Spin()\n  try\n    while true\n      let a = 1\n  catch failure\n    failure.Kind == ErrorKind.CancelledError\n");
        using CancellationTokenSource cancellation = new(TimeSpan.FromMilliseconds(50));

        ScriptValue result = await program.CallFunction("Spin", CallArguments.Empty, cancellation.Token);

        Assert.Equal("true", result.Describe());
    }

    [Fact]
    public async Task ExitIsNotCatchableButFinallyRuns()
    {
        IScriptProgram program = await harness.LoadText("function Main()\n  try\n    Exit(3)\n  catch failure\n    Print(\"caught\")\n  finally\n    Print(\"finally\")\n");

        ExitRequestedException exit = await Assert.ThrowsAsync<ExitRequestedException>(async () => await program.CallFunction("Main", CallArguments.Empty));

        Assert.Equal(3, exit.Code);
        Assert.Equal(["finally"], harness.Printed);
    }
}
