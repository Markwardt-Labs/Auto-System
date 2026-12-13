namespace Markwardt.ControlScript.Tests;

public sealed class NameCacheTests
{
    [Fact]
    public async Task AGlobalThatIsDefinedAgainIsSeenByCodeThatAlreadyReadIt()
    {
        ScriptHarness harness = new();
        IScriptProgram program = await harness.LoadText("function Read() => thisWindow\n");
        await program.Initialize();
        program.Globals.Define("thisWindow", new IntegerValue(1));
        ScriptValue first = await program.CallFunction("Read", CallArguments.Of([]));

        program.Globals.Define("thisWindow", new IntegerValue(2));

        V.Eq(V.I(1), first);
        V.Eq(V.I(2), await program.CallFunction("Read", CallArguments.Of([])));
    }

    [Fact]
    public void AScopeChangesItsVersionWhenItDeclaresAName()
    {
        ScriptScope scope = new();
        int before = scope.Version;

        scope.Declare("a", new IntegerValue(1));

        Assert.True(scope.Version > before);
    }
}
