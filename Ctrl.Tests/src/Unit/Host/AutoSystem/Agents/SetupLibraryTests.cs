namespace Markwardt.ControlScript.Tests;

public sealed class SetupLibraryTests : IDisposable
{
    private readonly AgentsHarness agents = new();

    public void Dispose()
        => agents.Dispose();

    [Fact]
    public async Task TheFirstRunStateIsAMapOfWhatThePagesShow()
    {
        agents.FirstRun.SetupGet(item => item.Step).Returns(AutoSystem.FirstRunStep.Password);
        agents.FirstRun.SetupGet(item => item.Log).Returns(["one", "two"]);
        agents.FirstRun.SetupGet(item => item.Percent).Returns(40);
        agents.FirstRun.SetupGet(item => item.CurrentTask).Returns("Working");

        MapValue state = (MapValue)await agents.Run("return FirstRun.State()");

        Assert.Equal("Password", ((TextValue)state.Get("step")).Text);
        Assert.Equal(2, ((ListValue)state.Get("log")).Items.Count);
        Assert.Equal(40, ((IntegerValue)state.Get("percent")).Value);
        Assert.IsType<NullValue>(state.Get("progress"));
    }

    [Fact]
    public async Task FirstRunCommandsReachTheStateMachine()
    {
        await agents.Run("FirstRun.Start()\nFirstRun.ConfirmNetwork()\nFirstRun.SetPassword(\"pw\")\nFirstRun.SkipPassword()\nFirstRun.ClearError()");

        agents.FirstRun.Verify(item => item.Start(It.IsAny<CancellationToken>()), Times.Once);
        agents.FirstRun.Verify(item => item.ConfirmNetwork(It.IsAny<CancellationToken>()), Times.Once);
        agents.FirstRun.Verify(item => item.SetPassword("pw", It.IsAny<CancellationToken>()), Times.Once);
        agents.FirstRun.Verify(item => item.SkipPassword(), Times.Once);
        agents.FirstRun.Verify(item => item.ClearError(), Times.Once);
    }

    [Fact]
    public async Task TheLockPasswordCanBeReadChangedAndRemovedAfterTheFirstRun()
    {
        agents.LockPassword.SetupGet(item => item.IsSet).Returns(true);
        Assert.True(((ConditionValue)await agents.Run("return FirstRun.LockPasswordIsSet()")).Value);

        await agents.Run("FirstRun.ChangeLockPassword(\"secret\")\nFirstRun.RemoveLockPassword()");
        agents.LockPassword.Verify(item => item.Set("secret", It.IsAny<CancellationToken>()), Times.Once);
        agents.LockPassword.Verify(item => item.Clear(), Times.Once);

        await Assert.ThrowsAsync<ScriptException>(() => agents.Run("FirstRun.ChangeLockPassword(\"\")"));
        agents.LockPassword.Verify(item => item.Set("", It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TheFirstRunAgentFlowIsAddressedByAFixedIdentifier()
    {
        Assert.Equal("first-run", ((TextValue)await agents.Run("return FirstRun.AgentFlow()")).Text);
    }

    [Fact]
    public async Task CreatingAFlowReturnsAnIdentifierThatClosesAgain()
    {
        Mock<AutoSystem.IAgentSetup> flow = new();
        agents.Setups.Setup(item => item.Create()).Returns(flow.Object);

        string id = ((TextValue)await agents.Run("return Setup.Create()")).Text;
        await agents.Run($"Setup.Close(\"{id}\")");

        flow.Verify(item => item.Reset(It.IsAny<CancellationToken>()), Times.Once);
        ScriptValue result = await agents.Run($"try\n  Setup.Reset(\"{id}\")\n  return \"found\"\ncatch failure\n  return failure.Message");
        Assert.Contains(id, ((TextValue)result).Text);
    }

    [Fact]
    public async Task AnUnknownFlowThrowsANotFoundError()
    {
        ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await agents.Run("return Setup.State(\"nope\")"));

        Assert.Equal("NotFoundError", exception.Error.Kind.Name);
    }

    [Fact]
    public async Task ChoosingAProviderAndFinishingGoThroughTheFlow()
    {
        Mock<AutoSystem.IAgentSetup> flow = new();
        agents.Setups.Setup(item => item.Create()).Returns(flow.Object);

        await agents.Run("constant id = Setup.Create()\nSetup.ChooseProvider(id, \"claude\")\nSetup.Finish(id, \"Mine\", \"sonnet\", Map(effort: \"high\"))");

        flow.Verify(item => item.ChooseProvider("claude", It.IsAny<CancellationToken>()), Times.Once);
        flow.Verify(item => item.Finish("Mine", "sonnet", It.Is<IReadOnlyDictionary<string, string>>(settings => settings["effort"] == "high"), It.IsAny<CancellationToken>()), Times.Once);
    }
}
