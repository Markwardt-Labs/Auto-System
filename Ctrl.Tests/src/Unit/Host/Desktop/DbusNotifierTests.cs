namespace Markwardt.ControlScript.Tests;

public sealed class DbusNotifierTests
{
    private readonly FakeDbusTransport transport = new();

    private DbusNotifier Create(params string[] capabilities)
    {
        DesktopProfile profile = new()
        {
            Session = new DesktopSession { Kind = "X11" },
            Backend = new FakeDesktopBackend(),
            Capabilities = new HashSet<string>(capabilities),
            Reasons = new Dictionary<string, string> { ["Notifications"] = "no daemon" },
        };
        return new DbusNotifier(transport, new FixedDesktopProvider(profile));
    }

    [Fact]
    public void ItIsSupportedWhenTheSessionHasANotificationService()
    {
        Assert.True(Create("Notifications").IsSupported);
        Assert.False(Create().IsSupported);
    }

    [Fact]
    public async Task NotifyCallsTheNotificationService()
    {
        await Create("Notifications").Notify(new Notification { Title = "Title", Body = "Body", Icon = "dialog-information" });
        DbusCall call = transport.Last;
        Assert.Equal("Session", transport.Calls[0].Bus);
        Assert.Equal("org.freedesktop.Notifications", call.Destination);
        Assert.Equal("/org/freedesktop/Notifications", call.Path);
        Assert.Equal("org.freedesktop.Notifications", call.Interface);
        Assert.Equal("Notify", call.Member);
        Assert.Equal("susssasa{sv}i", string.Concat(call.Arguments.Select(argument => argument.Signature)));
    }

    [Fact]
    public async Task NotifyPassesTheTextAndIcon()
    {
        await Create("Notifications").Notify(new Notification { Title = "T", Body = "B", Icon = "icon" });
        Assert.Equal("Control Script", transport.Last.Arguments[0].Scalar);
        Assert.Equal(0u, transport.Last.Arguments[1].Scalar);
        Assert.Equal("icon", transport.Last.Arguments[2].Scalar);
        Assert.Equal("T", transport.Last.Arguments[3].Scalar);
        Assert.Equal("B", transport.Last.Arguments[4].Scalar);
        Assert.Equal(-1, transport.Last.Arguments[7].Scalar);
    }

    [Fact]
    public async Task ANotificationWithoutAnIconSendsAnEmptyName()
    {
        await Create("Notifications").Notify(new Notification { Title = "T" });
        Assert.Equal(string.Empty, transport.Last.Arguments[2].Scalar);
    }

    [Theory]
    [InlineData("Low", 0)]
    [InlineData("Normal", 1)]
    [InlineData("Critical", 2)]
    [InlineData("Unknown", 1)]
    public async Task UrgencyIsAByteHint(string urgency, int expected)
    {
        await Create("Notifications").Notify(new Notification { Title = "T", Urgency = urgency });
        DbusValue entry = transport.Last.Arguments[6].Items[0];
        Assert.Equal("urgency", entry.Items[0].Scalar);
        Assert.Equal("y", entry.Items[1].Items[0].Signature);
        Assert.Equal((byte)expected, entry.Items[1].Items[0].Scalar);
    }

    [Fact]
    public async Task WithoutTheCapabilityNotifyThrowsUnsupportedError()
    {
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Create().Notify(new Notification { Title = "T" }));
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Contains("Notifications", error.Message);
        Assert.Empty(transport.Calls);
    }

    [Fact]
    public async Task ServiceErrorsBecomeProcessErrors()
    {
        transport.Handler = (_, _) => throw new DbusException("org.freedesktop.DBus.Error.NoReply", "slow");
        ScriptException error = await Assert.ThrowsAsync<ScriptException>(async () => await Create("Notifications").Notify(new Notification { Title = "T" }));
        Assert.Equal("ProcessError", error.Error.Kind.Name);
        Assert.Contains("org.freedesktop.DBus.Error.NoReply", error.Message);
    }
}
