namespace Markwardt.ControlScript.Tests;

public sealed class RemoteControlPolicyTests
{
    private IpcRequest Request(string method, JsonObject? parameters = null)
        => new() { Method = method, Parameters = parameters ?? [] };

    [Theory]
    [InlineData("eval")]
    [InlineData("call")]
    [InlineData("input")]
    [InlineData("store")]
    [InlineData("storage")]
    public void GuardedMethodsAreRefusedOnTheDefaultRuntime(string method)
    {
        RemoteControlPolicy policy = new(false, false);

        IpcException failure = Assert.Throws<IpcException>(() => policy.Authorize(Request(method)));

        Assert.Equal("PermissionError", failure.Kind);
        Assert.Contains("remoteControl", failure.Message);
    }

    [Theory]
    [InlineData("eval")]
    [InlineData("call")]
    [InlineData("input")]
    [InlineData("store")]
    [InlineData("storage")]
    public void GuardedMethodsAreAllowedOnHeadlessRuntimes(string method)
        => new RemoteControlPolicy(true, false).Authorize(Request(method));

    [Theory]
    [InlineData("eval")]
    [InlineData("call")]
    [InlineData("input")]
    [InlineData("store")]
    [InlineData("storage")]
    public void GuardedMethodsAreAllowedWithRemoteControl(string method)
        => new RemoteControlPolicy(false, true).Authorize(Request(method));

    [Theory]
    [InlineData("hello")]
    [InlineData("run")]
    [InlineData("check")]
    [InlineData("outline")]
    [InlineData("list")]
    [InlineData("stop")]
    [InlineData("reload")]
    [InlineData("logs.read")]
    [InlineData("logs.subscribe")]
    [InlineData("screenshot")]
    [InlineData("test")]
    [InlineData("shutdown")]
    [InlineData("trust")]
    public void OtherMethodsAreAlwaysAllowed(string method)
        => new RemoteControlPolicy(false, false).Authorize(Request(method));

    [Fact]
    public void InspectWithStateIsRefusedOnTheDefaultRuntime()
    {
        RemoteControlPolicy policy = new(false, false);

        Assert.Throws<IpcException>(() => policy.Authorize(Request("inspect", new JsonObject { ["state"] = true })));
    }

    [Fact]
    public void InspectWithoutStateIsAllowed()
    {
        RemoteControlPolicy policy = new(false, false);

        policy.Authorize(Request("inspect", new JsonObject { ["state"] = false }));
        policy.Authorize(Request("inspect"));
    }

    [Fact]
    public void InspectWithStateIsAllowedOnHeadlessRuntimes()
        => new RemoteControlPolicy(true, false).Authorize(Request("inspect", new JsonObject { ["state"] = true }));
}
