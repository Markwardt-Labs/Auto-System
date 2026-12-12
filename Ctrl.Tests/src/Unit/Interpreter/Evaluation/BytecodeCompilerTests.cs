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
        Assert.DoesNotContain(body.Instructions, instruction => instruction.Code is OpCode.Execute);
    }

    [Fact]
    public async Task NamesThatClosuresUseLiveInTheScope()
    {
        CompiledBody body = (await Compile("function Over(items, limit)\n  items.Where(item => item > limit)"))!;

        Assert.True(body.NeedsScope);
        Assert.Equal(1, body.Cells);
    }

    [Fact]
    public async Task ErrorHandlingMatchingAndSpreadsAreCompiled()
    {
        CompiledBody body = (await Compile("function Read(value, others)\n  let [first, ...rest] = [1, 2, 3]\n  try\n    match value\n      [a, b] => Add(a, ...others)\n      _ => value?.Length |> Double\n  catch error\n    null\n  finally\n    Print(first)"))!;

        Assert.DoesNotContain(body.Instructions, instruction => instruction.Code is OpCode.Execute);
        Assert.Equal(2, body.Regions.Count);
        Assert.Contains(body.Instructions, instruction => instruction.Code == OpCode.Pattern);
        Assert.Contains(body.Instructions, instruction => instruction.Code == OpCode.CallSpread);
    }

    [Fact]
    public async Task AReturnInAFinallyBodyIsCompiledToEndThatBody()
    {
        CompiledBody body = (await Compile("function Read(value)\n  try\n    value\n  finally\n    return 1"))!;

        Assert.DoesNotContain(body.Instructions, instruction => instruction.Code == OpCode.Execute);
        Assert.NotEmpty(body.Regions);
    }

    [Fact]
    public async Task AStateDeclarationRunsInterpretedAndItsNameLivesInACell()
    {
        CompiledBody body = (await Compile("function Hold()\n  state held = 1\n  held"))!;

        Assert.Single(body.Instructions, instruction => instruction.Code == OpCode.Execute);
        Assert.Contains(body.Instructions, instruction => instruction.Code == OpCode.BindCell);
        Assert.True(body.NeedsScope);
    }
}
