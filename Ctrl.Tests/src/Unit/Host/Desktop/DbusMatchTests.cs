namespace Markwardt.ControlScript.Tests;

public sealed class DbusMatchTests
{
    private DbusMessage Signal(string? path = "/a", string? iface = "i.f", string? member = "M", string? destination = null)
        => new() { Kind = DbusMessageKind.Signal, Path = path, Interface = iface, Member = member, Destination = destination };

    [Fact]
    public void AnEmptyMatchOnlyRequiresASignal()
        => Assert.Equal("type='signal'", new DbusMatch().Rule);

    [Fact]
    public void TheRuleListsEveryGivenFilter()
        => Assert.Equal("type='signal',sender='s.v',path='/p',interface='i.f',member='M'", new DbusMatch { Sender = "s.v", Path = "/p", Interface = "i.f", Member = "M" }.Rule);

    [Fact]
    public void QuotesAndBackslashesInValuesAreEscaped()
        => Assert.Equal("type='signal',member='a'\\''b\\\\c'", new DbusMatch { Member = "a'b\\c" }.Rule);

    [Fact]
    public void AnEmptyMatchAcceptsAnySignal()
        => Assert.True(new DbusMatch().Accepts(Signal()));

    [Theory]
    [InlineData("/a", null, null, true)]
    [InlineData("/b", null, null, false)]
    [InlineData(null, "i.f", null, true)]
    [InlineData(null, "x.y", null, false)]
    [InlineData(null, null, "M", true)]
    [InlineData(null, null, "N", false)]
    [InlineData("/a", "i.f", "M", true)]
    [InlineData("/a", "i.f", "N", false)]
    public void PathInterfaceAndMemberFiltersApply(string? path, string? iface, string? member, bool accepted)
        => Assert.Equal(accepted, new DbusMatch { Path = path, Interface = iface, Member = member }.Accepts(Signal()));

    [Fact]
    public void NonSignalsAreRejected()
        => Assert.False(new DbusMatch().Accepts(new DbusMessage { Kind = DbusMessageKind.MethodReturn }));

    [Fact]
    public void DirectedSignalsAreRejected()
        => Assert.False(new DbusMatch().Accepts(Signal(destination: ":1.5")));

    [Fact]
    public void TheSenderIsLeftToTheBus()
        => Assert.True(new DbusMatch { Sender = "org.example" }.Accepts(new DbusMessage { Kind = DbusMessageKind.Signal, Sender = ":1.9" }));
}
