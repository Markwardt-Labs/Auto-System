namespace Markwardt.ControlScript.Tests;

public sealed class ImplicitParameterNestingTests
{
    private readonly ScriptHarness harness = new();

    [Fact]
    public async Task AnUnderscoreAloneInANestedCallBelongsToTheEnclosingArgument()
        => Assert.Equal("[2, 3]", await harness.Eval("[1, 2, 3].Where(IsBig(_))", "function IsBig(value) => value > 1"));

    [Fact]
    public async Task TheSameHoldsForSeveralLevelsOfCalls()
        => Assert.Equal("[false, true]", await harness.Eval("[1, 2].Select(Not(IsOne(_)))", "function IsOne(value) => value == 1", "function Not(flag) => !flag"));

    [Fact]
    public async Task AnUnderscoreThatIsNotAloneStaysWithItsOwnArgument()
        => Assert.Equal("[[2, 4], [6, 8]]", await harness.Eval("[[1, 2], [3, 4]].Select(_.Select(_ * 2))"));

    [Fact]
    public async Task ABareUnderscoreArgumentAtTheTopIsStillALambda()
        => Assert.Equal("\"[X]\"", await harness.Eval("let f = Compose(_, \"[{_}]\")\nf(\"X\")", "function Compose(first, second) => value => second(first(value))"));

    [Fact]
    public async Task ACallOnTheItemInsideANestedCallStillWorks()
        => Assert.Equal("[\"A\", \"B\"]", await harness.Eval("[\"a\", \"b\"].Select(Upper(_))", "function Upper(text) => text.ToUpperCase()"));

    [Fact]
    public async Task AMemberOfTheItemPassedToANestedCallWorks()
        => Assert.Equal("[1, 3]", await harness.Eval("[Map(size: 1), Map(size: 3)].Select(Same(_.size))", "function Same(value) => value"));
}
