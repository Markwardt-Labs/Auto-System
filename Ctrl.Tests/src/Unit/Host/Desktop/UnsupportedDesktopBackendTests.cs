namespace Markwardt.ControlScript.Tests;

public sealed class UnsupportedDesktopBackendTests
{
    private readonly UnsupportedDesktopBackend backend = new("None", new Dictionary<string, string> { ["SendInput"] = "no session" });

    private async Task<ScriptException> Error(Func<ValueTask> call)
        => await Assert.ThrowsAsync<ScriptException>(async () => await call());

    [Fact]
    public void ItHasNoCapabilities()
    {
        Assert.Empty(backend.Capabilities);
        Assert.Equal("None", backend.Name);
    }

    [Fact]
    public void ReasonsComeFromTheMap()
    {
        Assert.Equal("no session", backend.Reason("SendInput"));
        Assert.Contains("does not provide", backend.Reason("CaptureScreen"));
    }

    [Fact]
    public async Task DisplaysAreEmpty()
        => Assert.Empty(await backend.Displays());

    [Theory]
    [InlineData("ListWindows")]
    public async Task ListingNamesTheCapability(string capability)
    {
        ScriptException error = await Error(async () => await backend.Windows());
        Assert.Equal("UnsupportedError", error.Error.Kind.Name);
        Assert.Contains(capability, error.Message);
    }

    [Fact]
    public async Task WindowControlNamesControlWindows()
    {
        foreach (Func<ValueTask> call in new Func<ValueTask>[]
        {
            () => backend.Focus("1"),
            () => backend.Close("1"),
            () => backend.Minimize("1"),
            () => backend.Maximize("1"),
            () => backend.Restore("1"),
            () => backend.Move("1", 0, 0, null, null),
        })
        {
            ScriptException error = await Error(call);
            Assert.Equal("UnsupportedError", error.Error.Kind.Name);
            Assert.Contains("ControlWindows", error.Message);
            Assert.Equal("ControlWindows", ((StringValue)((MapValue)error.Error.Data).Get("Capability")).Text);
        }
    }

    [Fact]
    public async Task InputNamesSendInputAndTheReason()
    {
        foreach (Func<ValueTask> call in new Func<ValueTask>[]
        {
            () => backend.SendKey("A", []),
            () => backend.TypeText("x"),
            () => backend.MovePointer(0, 0),
            () => backend.ClickPointer("Left", 1),
            () => backend.ScrollPointer(0, 1),
            async () => await backend.PointerPosition(),
        })
        {
            ScriptException error = await Error(call);
            Assert.Contains("SendInput", error.Message);
            Assert.Contains("no session", error.Message);
        }
    }

    [Fact]
    public async Task ScreenshotsAndHotkeysNameTheirCapabilities()
    {
        Assert.Contains("CaptureScreen", (await Error(async () => await backend.Screenshot(new DesktopCaptureRequest()))).Message);
        Assert.Contains("GlobalHotkeys", (await Error(async () => await backend.RegisterHotkey("A", ["Control"], () => ValueTask.CompletedTask))).Message);
    }
}
