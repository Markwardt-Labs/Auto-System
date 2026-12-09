namespace Markwardt.AutoSystem.Tests;

public sealed class SignInCodeReceiverTests
{
    private static int FreePort()
    {
        using TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    [Fact]
    public async Task AValidCodeCompletesTheReceiverAndABadOneDoesNot()
    {
        await using ISignInCodeReceiver receiver = SignInCodeReceiver.Start(FreePort());
        using HttpClient http = new();
        HttpResponseMessage bad = await http.PostAsync($"http://127.0.0.1:{receiver.Port}/code", new StringContent("not a code"));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.False(receiver.Code.IsCompleted);

        HttpResponseMessage good = await http.PostAsync($"http://127.0.0.1:{receiver.Port}/code", new StringContent("qm0UEfKbqlOwSRKJquKg#B-fKQR0q_YnOo8psuFc"));
        Assert.Equal(HttpStatusCode.NoContent, good.StatusCode);
        Assert.Equal("qm0UEfKbqlOwSRKJquKg#B-fKQR0q_YnOo8psuFc", await receiver.Code.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task OtherPathsAndMethodsAreRefused()
    {
        await using ISignInCodeReceiver receiver = SignInCodeReceiver.Start(FreePort());
        using HttpClient http = new();
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"http://127.0.0.1:{receiver.Port}/code")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync($"http://127.0.0.1:{receiver.Port}/other", new StringContent("x"))).StatusCode);
    }

    [Fact]
    public void TheBrowserExtensionShippedInTheImageMatchesTheReceiver()
    {
        string root = Path.Combine(ChrootRoot.Repository, "Image", "rootfs", "usr", "share", "auto-system", "firefox-signin");
        Assert.Contains($":{SignInCodeReceiver.DefaultPort}/code", File.ReadAllText(Path.Combine(root, "background.js")), StringComparison.Ordinal);
        Assert.True(SignInCodeReceiver.IsCode("qm0UEfKbqlOwSRKJquKg#B-fKQR0q_YnOo8psuFc"));
        Assert.False(SignInCodeReceiver.IsCode("short#code"));
    }
}
