namespace Markwardt.ControlScript.Tests;

public sealed class ParameterLayoutTests
{
    private async Task<ParameterLayout> Layout(string parameters)
    {
        ScriptHarness harness = new();
        IScriptProgram program = await harness.LoadText($"function F({parameters}) => null\n");
        return new ParameterLayout(program.Modules[0].Syntax.Statements.OfType<FunctionDeclarationSyntax>().First().Parameters);
    }

    [Theory]
    [InlineData("", 0, -1)]
    [InlineData("a, b", 2, -1)]
    [InlineData("a, b = 1", 1, -1)]
    [InlineData("a, ...others", 1, 1)]
    [InlineData("a, ...others, last = 1", 1, 1)]
    [InlineData("a, ...others, last", int.MaxValue, 1)]
    public async Task ArgumentCountsFollowTheDeclaration(string parameters, int required, int rest)
    {
        ParameterLayout layout = await Layout(parameters);

        Assert.Equal(required, layout.RequiredArgumentCount);
        Assert.Equal(rest, layout.RestIndex);
    }

    [Fact]
    public async Task OnlyParametersWithoutAnnotationsAreResolvedOnce()
    {
        ParameterLayout untyped = await Layout("a, b = 1");

        Assert.Equal(["a", "b"], untyped.Untyped!.Select(parameter => parameter.Name));
        Assert.Null((await Layout("a, b: Integer")).Untyped);
    }
}
