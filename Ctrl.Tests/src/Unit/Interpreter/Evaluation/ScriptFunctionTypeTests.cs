namespace Markwardt.ControlScript.Tests;

public sealed class ScriptFunctionTypeTests
{
    private readonly string apply = "function Apply(action: Function(Integer, String))\n  action(1, \"a\")\n";

    [Theory]
    [InlineData("Apply((number, text) => \"{number}{text}\")", "\"1a\"")]
    [InlineData("Apply(number => number)", "1")]
    [InlineData("Apply(() => 7)", "7")]
    [InlineData("Apply((first, second, third = 3) => third)", "3")]
    public async Task AFunctionThatRequiresNoMoreThanTheTypePassesCanBeBoundAndCalled(string call, string expected)
        => Assert.Equal(expected, await new ScriptHarness().Eval(call, apply));

    [Theory]
    [InlineData("Apply((a, b, c) => 1)")]
    [InlineData("Apply(1)")]
    [InlineData("Apply(null)")]
    [InlineData("let action: Function() = value => value")]
    [InlineData("let action: Function(Integer)? = (a, b) => a")]
    [InlineData("let action: Function(Integer) | String = (a, b) => a")]
    [InlineData("let action: Function() = () => 1\naction = value => value")]
    [InlineData("let actions: List<Function()> = [value => value]")]
    public async Task BindingAnythingElseIsATypeError(string code)
        => Assert.Equal("TypeError", await new ScriptHarness().FailureKind(code, apply));

    [Fact]
    public async Task TheMessageSaysHowManyParametersAreRequired()
    {
        ScriptException error = await new ScriptHarness().Fails("let action: Function(Integer) = (a, b) => a");
        Assert.Contains("Expected Function(Integer) but the function 'lambda' requires 2 parameters and the type passes 1", error.Message);
    }

    [Theory]
    [InlineData("let action: Function(Integer)? = null\naction", "null")]
    [InlineData("let action: Function(Integer)? = () => 2\naction(5)", "2")]
    [InlineData("let action: (Function(Integer) -> String)? = () => 2\naction(5)", "2")]
    [InlineData("let action: Function(Integer) | String = \"text\"\naction", "\"text\"")]
    [InlineData("let action: Function(Integer) | String = () => 3\naction(1)", "3")]
    [InlineData("let actions: List<Function(Integer)> = [() => 4]\nactions[0](1)", "4")]
    [InlineData("let action: Function = (a, b, c) => a\naction is Function(Integer)", "false")]
    [InlineData("let action: Function = a => a\naction is Function(Integer, Integer)", "true")]
    public async Task NullableUnionAndListFormsWork(string code, string expected)
        => Assert.Equal(expected, await new ScriptHarness().Eval(code));

    [Fact]
    public async Task APlainFunctionAnnotationAcceptsAnyFunctionAndKeepsItsCallRules()
    {
        Assert.Equal("1", await new ScriptHarness().Eval("let action: Function = (a, b) => a\naction(1, 2)"));
        Assert.Equal("TypeError", await new ScriptHarness().FailureKind("let action: Function = () => 1\naction(1)"));
    }

    [Fact]
    public async Task ReturnTypesAreNotCheckedWhenCalled()
        => Assert.Equal("5", await new ScriptHarness().Eval("let action: Function() -> String = () => 5\naction()"));

    [Fact]
    public async Task RecordFieldsAndReturnTypesAreBoundToo()
    {
        string declarations = "record Row\n  Format: Function(Integer) -> String\n\nfunction Make() -> Function(Integer)\n  () => 9\n\nfunction Wrong() -> Function()\n  value => value\n";
        Assert.Equal("\"x\"", await new ScriptHarness().Eval("Row(() => \"x\").Format(1)", declarations));
        Assert.Equal("9", await new ScriptHarness().Eval("Make()(2)", declarations));
        Assert.Equal("TypeError", await new ScriptHarness().FailureKind("Row((a, b) => a)", declarations));
        Assert.Equal("TypeError", await new ScriptHarness().FailureKind("Wrong()", declarations));
    }

    [Fact]
    public async Task ABoundFunctionStaysEqualToTheFunction()
        => Assert.Equal("true", await new ScriptHarness().Eval("let bound: Function(Integer) = Twice\nlet again: Function(Integer, Integer) = bound\nbound == Twice && again == bound && [Twice].Contains(bound)", "function Twice()\n  2\n"));

    [Fact]
    public async Task ABuiltInFunctionTakesNoMoreThanItDeclares()
    {
        Assert.Equal("\"3\"", await new ScriptHarness().Eval("let show: Function(Integer, Integer) -> String = ToString\nshow(3, 4)"));
        Assert.Equal("TypeError", await new ScriptHarness().FailureKind("let show: Function() = ToString"));
    }

    [Fact]
    public async Task EnumerationShorthandResolvesThroughTheSignatureOfAnAnnotatedCallback()
    {
        string declarations = "enumeration Mood\n  Calm, Wild\n\nfunction Pick(choose: Function(Mood))\n  choose(.Wild)\n\nfunction Make(create: Function() -> Mood)\n  create()\n";
        Assert.Equal("Mood.Wild", await new ScriptHarness().Eval("Pick(value => value)", declarations));
        Assert.Equal("null", await new ScriptHarness().Eval("Pick(() => null)", declarations));
        Assert.Equal("Mood.Calm", await new ScriptHarness().Eval("Make(() => .Calm)", declarations));
        Assert.Equal("ValueError", await new ScriptHarness().FailureKind("let action = value => value\naction(.Wild)", declarations));
    }
}
