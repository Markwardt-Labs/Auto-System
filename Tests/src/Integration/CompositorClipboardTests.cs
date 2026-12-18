namespace Markwardt.AutoSystem.Tests;

/// <summary>The compositor remembers what was copied lately, newest first, and puts an item back on request.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorClipboardTests
{
    private static async Task<List<string>> Items(CompositorRawClient raw)
    {
        JsonObject reply = await raw.Ok("get_clipboard");
        return reply["items"]!.AsArray().Select(item => item!.GetValue<string>()).ToList();
    }

    private static async Task Until(CompositorRawClient raw, Func<List<string>, bool> condition, string what)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(15);
        List<string> items = await Items(raw);
        while (!condition(items))
        {
            Assert.True(DateTime.UtcNow < deadline, $"Waited for {what}, the history is: {string.Join(" | ", items)}");
            await Task.Delay(200);
            items = await Items(raw);
        }
    }

    private static async Task<string> Paste(CompositorHarness harness)
    {
        System.Diagnostics.Process paste = harness.StartProgram(null, "wl-paste", "--no-newline");
        string text = await paste.StandardOutput.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(15));
        await paste.WaitForExitAsync();
        return text;
    }

    [CompositorFact("wl-copy")]
    public async Task CopiedTextIsRememberedNewestFirstWithoutRepeatsAndCanBePutBackOrForgotten()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        Assert.Empty(await Items(raw));

        harness.StartProgram(null, "wl-copy", "first line");
        await Until(raw, items => items.SequenceEqual(["first line"]), "the first copy");
        harness.StartProgram(null, "wl-copy", "second\nwith two lines");
        await Until(raw, items => items.SequenceEqual(["second\nwith two lines", "first line"]), "the second copy");
        harness.StartProgram(null, "wl-copy", "first line");
        await Until(raw, items => items.SequenceEqual(["first line", "second\nwith two lines"]), "the repeat moving up");

        await raw.Ok("set_clipboard", new JsonObject { ["text"] = "put back" });
        Assert.Equal("put back", await Paste(harness));
        Assert.Equal(["put back", "first line", "second\nwith two lines"], await Items(raw));
        await Task.Delay(1000);
        Assert.Equal(["put back", "first line", "second\nwith two lines"], await Items(raw));

        await raw.Ok("clear_clipboard");
        Assert.Empty(await Items(raw));
        Assert.Equal(string.Empty, await Paste(harness));
    }

    [CompositorFact]
    public async Task OnlyTwentyItemsAreKeptAndNothingEmptyIsSet()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);
        for (int index = 0; index < 25; index++)
        {
            await raw.Ok("set_clipboard", new JsonObject { ["text"] = $"item {index}" });
        }

        List<string> items = await Items(raw);
        Assert.Equal(20, items.Count);
        Assert.Equal("item 24", items[0]);
        Assert.Equal("item 5", items[^1]);
        Assert.Equal("bad arguments", await raw.Fails("set_clipboard", new JsonObject { ["text"] = string.Empty }));
    }

    [CompositorFact("wl-copy")]
    public async Task ASecretIsOnTheClipboardButNotInTheHistory()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        await raw.Ok("set_clipboard", new JsonObject { ["text"] = "kept" });
        await raw.Ok("set_clipboard", new JsonObject { ["text"] = "s3cret!", ["secret"] = true });

        Assert.Equal("s3cret!", await Paste(harness));
        await Task.Delay(1000);
        Assert.Equal(["kept"], await Items(raw));
    }
}
