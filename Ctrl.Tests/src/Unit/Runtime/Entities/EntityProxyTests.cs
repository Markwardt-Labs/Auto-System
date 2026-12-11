namespace Markwardt.ControlScript.Tests;

public sealed class EntityProxyTests
{
    [Fact]
    public void ReadsAreForwardedToTheLiveEntityByName()
    {
        Mock<IEntityRuntime> entity = new();
        entity.Setup(candidate => candidate.GetMember("IsRunning")).Returns(ConditionValue.True);
        Mock<IEntityHost> host = new();
        host.Setup(candidate => candidate.Find("Tick")).Returns(entity.Object);
        Assert.Equal("true", new EntityProxy(host.Object, "Timer", "Tick").GetMember("IsRunning").Describe());
    }

    [Fact]
    public void AReplacedEntityIsFoundOnTheNextRead()
    {
        Mock<IEntityRuntime> first = new();
        Mock<IEntityRuntime> second = new();
        first.Setup(candidate => candidate.GetMember("X")).Returns(new IntegerValue(1));
        second.Setup(candidate => candidate.GetMember("X")).Returns(new IntegerValue(2));
        Mock<IEntityHost> host = new();
        IEntityRuntime? current = first.Object;
        host.Setup(candidate => candidate.Find("Tick")).Returns(() => current);
        EntityProxy proxy = new(host.Object, "Timer", "Tick");
        Assert.Equal("1", proxy.GetMember("X").Describe());
        current = second.Object;
        Assert.Equal("2", proxy.GetMember("X").Describe());
    }

    [Fact]
    public void AMissingEntityIsUnsupportedAndNamesTheMember()
    {
        Mock<IEntityHost> host = new();
        ScriptException failure = Assert.Throws<ScriptException>(() => new EntityProxy(host.Object, "Timer", "Tick").GetMember("Start"));
        Assert.Equal("UnsupportedError", failure.Error.Kind.Name);
        Assert.Contains("Tick.Start", failure.Message);
        Assert.Contains("timer", failure.Message);
    }
}
