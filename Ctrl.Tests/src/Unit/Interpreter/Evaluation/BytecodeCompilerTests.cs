namespace Markwardt.ControlScript.Tests;

public sealed class BytecodeCompilerTests
{
    private async Task<CompiledBody?> Compile(string function)
    {
        ScriptHarness harness = new();
        IScriptProgram program = await harness.LoadText(function + "\n");
        FunctionDeclarationSyntax declaration = program.Modules[0].Syntax.Statements.OfType<FunctionDeclarationSyntax>().First();
        IEvaluator evaluator = program.Evaluator;
        return new BytecodeCompiler(evaluator, new SyntaxWalker()).Compile(declaration.Parameters, declaration.Body, null);
    }

    [Fact]
    public async Task LocalsLiveInRegisters()
    {
        CompiledBody body = (await Compile("function Sum(count)\n  let total = 0\n  for i in 0..count\n    total += i\n  total"))!;

        Assert.False(body.NeedsScope);
        Assert.Equal(0, body.Cells);
        Assert.DoesNotContain(body.Instructions, instruction => instruction.Code is OpCode.Evaluate or OpCode.Execute);
    }

    [Fact]
    public async Task NamesThatClosuresUseLiveInTheScope()
    {
        CompiledBody body = (await Compile("function Over(items, limit)\n  items.Where(item => item > limit)"))!;

        Assert.True(body.NeedsScope);
        Assert.Equal(1, body.Cells);
    }

    [Fact]
    public async Task RareConstructsAreLeftToTheInterpreterOneAtATime()
    {
        CompiledBody body = (await Compile("function Read(value)\n  let twice = value * 2\n  try\n    twice\n  catch\n    null"))!;

        Assert.Single(body.Instructions, instruction => instruction.Code == OpCode.Execute);
        Assert.Contains(body.Instructions, instruction => instruction.Code == OpCode.Multiply);
    }

    [Fact]
    public async Task ABodyThatDeclaresStateIsInterpreted()
        => Assert.Null(await Compile("function Hold()\n  state held = 1\n  held"));
}
