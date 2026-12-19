namespace Markwardt.AutoSystem.Tests;

/// <summary>The compositor keeps the last notifications that were not urgent, so that what was missed can be read later.</summary>
[Trait("Category", "Slow")]
public sealed class CompositorNotificationTests
{
    [CompositorFact]
    public async Task OnlyNotUrgentNotificationsAreKeptTheOldestOnesFallOffAndTheyCanBeForgotten()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        Assert.Empty((await raw.Ok("get_notifications"))["items"]!.AsArray());

        await raw.Ok("notify", new JsonObject { ["title"] = "Mail", ["body"] = "Two new messages", ["timeout_ms"] = 500 });
        await raw.Ok("notify", new JsonObject { ["title"] = "Battery almost empty", ["body"] = "5% left", ["timeout_ms"] = 500, ["urgent"] = true });
        JsonArray items = (await raw.Ok("get_notifications"))["items"]!.AsArray();
        Assert.Single(items);
        Assert.Equal("Mail", items[0]!["title"]!.GetValue<string>());
        Assert.Equal("Two new messages", items[0]!["body"]!.GetValue<string>());
        Assert.True(items[0]!["time_ms"]!.GetValue<long>() > 1_700_000_000_000);

        for (int index = 0; index < 32; index++)
        {
            await raw.Ok("notify", new JsonObject { ["title"] = $"n{index}", ["body"] = string.Empty, ["timeout_ms"] = 100 });
        }

        items = (await raw.Ok("get_notifications"))["items"]!.AsArray();
        Assert.Equal(30, items.Count);
        Assert.Equal("n2", items[0]!["title"]!.GetValue<string>());
        Assert.Equal("n31", items[29]!["title"]!.GetValue<string>());

        await raw.Ok("clear_notifications");
        Assert.Empty((await raw.Ok("get_notifications"))["items"]!.AsArray());
    }

    [CompositorFact]
    public async Task AToastOfAGroupReplacesTheOneThatIsStillShowing()
    {
        await using CompositorHarness harness = new();
        await harness.Start("1280x720", "primary = HEADLESS-1");
        await using CompositorRawClient raw = CompositorRawClient.Connect(harness);

        async Task<string> SecondToast(string name)
        {
            await harness.Client.Screenshot($"/run/autosys/{name}.png", "HEADLESS-1");
            return PngImage.Load(Path.Combine(harness.RunDirectory, $"{name}.png")).Pixel(780, 150);
        }

        string background = await SecondToast("empty");
        await raw.Ok("notify", new JsonObject { ["title"] = "Volume 40%", ["timeout_ms"] = 20000, ["urgent"] = true, ["group"] = "key" });
        await raw.Ok("notify", new JsonObject { ["title"] = "Volume 45%", ["timeout_ms"] = 20000, ["urgent"] = true, ["group"] = "key" });
        await Task.Delay(500);
        Assert.Equal(background, await SecondToast("grouped"));

        await raw.Ok("notify", new JsonObject { ["title"] = "Mail", ["timeout_ms"] = 20000, ["urgent"] = true });
        await raw.Ok("notify", new JsonObject { ["title"] = "Mail", ["timeout_ms"] = 20000, ["urgent"] = true });
        await Task.Delay(500);
        Assert.NotEqual(background, await SecondToast("stacked"));
    }
}
