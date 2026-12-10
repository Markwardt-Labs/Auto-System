namespace Markwardt.AutoSystem.Tests;

public sealed class RescueNetworkMenuTests
{
    private readonly FakeRescueConsole console = new();
    private readonly Mock<INetworkManager> network = new();

    [Fact]
    public async Task ConnectsToAWifiNetwork()
    {
        network.Setup(n => n.Devices(It.IsAny<CancellationToken>())).ReturnsAsync([new NetworkDevice("wlan0", "wifi", "disconnected"), new NetworkDevice("lo", "loopback", "unmanaged")]);
        network.Setup(n => n.Scan(It.IsAny<CancellationToken>())).ReturnsAsync([new WifiNetwork("Home", 80, true, false), new WifiNetwork("Open", 40, false, true)]);
        network.Setup(n => n.ConnectWifi("Home", "pass", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Show("w", "1", "pass", "w", "2", "w", "9", "w", "1", null, "c", "");

        network.Verify(n => n.ConnectWifi("Home", "pass", It.IsAny<CancellationToken>()));
        network.Verify(n => n.ConnectWifi("Open", null, It.IsAny<CancellationToken>()));
        Assert.Contains("wlan0", console.Text);
        Assert.DoesNotContain("loopback", console.Text);
        Assert.Contains("There is no wired device.", console.Text);
        Assert.Contains("That did not work. Check the password.", console.Text);
    }

    [Fact]
    public async Task ConnectsAWiredDevice()
    {
        network.Setup(n => n.Devices(It.IsAny<CancellationToken>())).ReturnsAsync([new NetworkDevice("eth0", "ethernet", "disconnected")]);
        network.Setup(n => n.Scan(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        network.Setup(n => n.IsOnline(It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Show("c", "w", "what", null);

        network.Verify(n => n.ConnectDevice("eth0", It.IsAny<CancellationToken>()));
        Assert.Contains("The computer is online.", console.Text);
        Assert.Contains("No Wi-Fi networks were found.", console.Text);
    }

    private async Task Show(params string?[] lines)
    {
        foreach (string? line in lines)
        {
            console.Lines.Enqueue(line);
        }

        await new NetworkMenu(console, network.Object).Show().WaitAsync(TimeSpan.FromSeconds(10));
    }
}
