namespace Markwardt.AutoSystem.Tests;

public sealed class NetworkManagerTests
{
    [Fact]
    public void SplitHandlesEscapedColons()
        => Assert.Equal(["*", "My:Net", "80", "WPA2"], NetworkManager.Split("*:My\\:Net:80:WPA2"));

    [Fact]
    public async Task ScanKeepsTheStrongestEntryPerNetworkAndSortsBySignal()
    {
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("nmcli", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, " :Home:40:WPA2\n*:Home:70:WPA2\n :Cafe:90:\n :  :10:WPA2\n", string.Empty));
        IReadOnlyList<WifiNetwork> networks = await new NetworkManager(runner.Object).Scan();
        Assert.Equal(["Cafe", "Home"], networks.Select(n => n.Ssid));
        Assert.False(networks[0].Secured);
        Assert.True(networks[1].InUse);
        Assert.Equal(70, networks[1].Signal);
    }

    [Fact]
    public async Task ConnectPassesThePasswordOnlyWhenGiven()
    {
        List<string[]> calls = [];
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("nmcli", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, args, _, _) => calls.Add([.. args]))
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));
        NetworkManager manager = new(runner.Object);
        Assert.True(await manager.ConnectWifi("Home", "secret"));
        Assert.True(await manager.ConnectWifi("Open", null));
        Assert.Equal(["device", "wifi", "connect", "Home", "password", "secret"], calls[0]);
        Assert.Equal(["device", "wifi", "connect", "Open"], calls[1]);
    }

    [Theory]
    [InlineData("connected:full", true)]
    [InlineData("connected:unknown", true)]
    [InlineData("connected:limited", false)]
    [InlineData("connected:portal", false)]
    [InlineData("disconnected:none", false)]
    [InlineData("", false)]
    public async Task OnlineMeansConnectedWithoutAKnownProblem(string output, bool expected)
    {
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("nmcli", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(0, output + "\n", string.Empty));
        Assert.Equal(expected, await new NetworkManager(runner.Object).IsOnline());
    }

    [Fact]
    public async Task AMissingNmcliIsOffline()
    {
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("nmcli", It.IsAny<IEnumerable<string>>(), null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProcessResult(127, string.Empty, "missing"));
        Assert.False(await new NetworkManager(runner.Object).IsOnline());
    }
}
