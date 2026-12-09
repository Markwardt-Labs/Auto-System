namespace Markwardt.ControlScript.Tests;

public sealed class NotifierTests
{
    [Fact]
    public async Task MemoryNotifierRecordsEveryNotificationInOrder()
    {
        MemoryNotifier notifier = new();

        await notifier.Notify(new Notification { Title = "one" });
        await notifier.Notify(new Notification { Title = "two", Body = "b", Urgency = "Critical", Icon = "i" });

        Assert.Equal(["one", "two"], notifier.Sent.Select(sent => sent.Title));
        Assert.Equal("Critical", notifier.Sent[1].Urgency);
        Assert.Equal("i", notifier.Sent[1].Icon);
    }

    [Fact]
    public void MemoryNotifierIsAlwaysSupported()
        => Assert.True(new MemoryNotifier().IsSupported);

    [Fact]
    public void NotificationDefaultsAreNormalUrgencyAndEmptyBody()
    {
        Notification notification = new() { Title = "t" };

        Assert.Equal(string.Empty, notification.Body);
        Assert.Equal("Normal", notification.Urgency);
        Assert.Null(notification.Icon);
    }

    [Fact]
    public async Task SentIsASnapshotThatLaterNotificationsDoNotChange()
    {
        MemoryNotifier notifier = new();
        await notifier.Notify(new Notification { Title = "a" });
        IReadOnlyList<Notification> snapshot = notifier.Sent;

        await notifier.Notify(new Notification { Title = "b" });

        Assert.Single(snapshot);
        Assert.Equal(2, notifier.Sent.Count);
    }

    [Fact]
    public async Task MemoryNotifierIsThreadSafe()
    {
        MemoryNotifier notifier = new();

        await Task.WhenAll(Enumerable.Range(0, 100).Select(index => notifier.Notify(new Notification { Title = index.ToString(System.Globalization.CultureInfo.InvariantCulture) }).AsTask()));

        Assert.Equal(100, notifier.Sent.Count);
    }

    [Fact]
    public void ARecordWithTheSameValuesIsEqual()
        => Assert.Equal(new Notification { Title = "t", Body = "b" }, new Notification { Title = "t", Body = "b" });
}
