namespace Markwardt.ControlScript.Tests;

public sealed class StoreAdminTests : IDisposable
{
    public StoreAdminTests()
        => admin = new StoreAdmin(host.Services.Store, host.Services.StoreAccess, new StoreKeys());

    private readonly HostFixture host = new();
    private readonly StoreAdmin admin;

    public void Dispose()
        => host.Dispose();

    [Fact]
    public async Task SetAndGetRoundTrip()
    {
        await admin.Set("theme", "{\"dark\":true}");

        StoreEntry? entry = await admin.Get("theme");

        Assert.NotNull(entry);
        Assert.Equal("{\"dark\":true}", entry.Json);
    }

    [Fact]
    public async Task GetOfAMissingKeyIsNull()
        => Assert.Null(await admin.Get("missing"));

    [Theory]
    [InlineData("")]
    [InlineData("bad key")]
    [InlineData("a/../b")]
    [InlineData("a//b")]
    public async Task InvalidKeysAreRejected(string key)
    {
        await Assert.ThrowsAsync<ScriptException>(async () => await admin.Set(key, "1"));
        await Assert.ThrowsAsync<ScriptException>(async () => await admin.Get(key).AsTask());
    }

    [Theory]
    [InlineData("{bad")]
    [InlineData("")]
    [InlineData("undefined")]
    public async Task InvalidJsonIsAValueError(string json)
    {
        ScriptException failure = await Assert.ThrowsAsync<ScriptException>(async () => await admin.Set("k", json));

        Assert.Equal("ValueError", failure.Error.Kind.Name);
    }

    [Fact]
    public async Task ListIsOrderedAndFilteredByPrefix()
    {
        await admin.Set("b/2", "2");
        await admin.Set("b/1", "1");
        await admin.Set("c/1", "3");

        IReadOnlyList<StoreEntry> entries = await admin.List("b/");

        Assert.Equal(["b/1", "b/2"], entries.Select(entry => entry.Key));
    }

    [Fact]
    public async Task ListWithAnEmptyPrefixReturnsEverything()
    {
        await admin.Set("a", "1");
        await admin.Set("b", "2");

        Assert.Equal(2, (await admin.List(string.Empty)).Count);
    }

    [Fact]
    public async Task RemoveReportsExistence()
    {
        await admin.Set("k", "1");

        Assert.True(await admin.Remove("k"));
        Assert.False(await admin.Remove("k"));
        Assert.Null(await admin.Get("k"));
    }

    [Fact]
    public async Task ExportHoldsParsedValues()
    {
        await admin.Set("a/x", "[1,2]");
        await admin.Set("a/y", "\"s\"");

        JsonObject export = await admin.Export("a/");

        Assert.Equal(2, export.Count);
        Assert.Equal(2, export["a/x"]!.AsArray().Count);
        Assert.Equal("s", export["a/y"]!.GetValue<string>());
    }

    [Fact]
    public async Task ImportWritesEveryKeyOrNone()
    {
        JsonObject values = new() { ["good"] = 1, ["bad key"] = 2 };

        await Assert.ThrowsAsync<ScriptException>(async () => await admin.Import(values));

        Assert.Null(await admin.Get("good"));
    }

    [Fact]
    public async Task ImportCountsKeys()
    {
        int count = await admin.Import(new JsonObject { ["a"] = 1, ["b"] = JsonNode.Parse("{\"x\":null}") });

        Assert.Equal(2, count);
        Assert.Equal("{\"x\":null}", (await admin.Get("b"))!.Json.Replace(" ", string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ImportWithNullValues()
    {
        await admin.Import(new JsonObject { ["n"] = null });

        Assert.Equal("null", (await admin.Get("n"))!.Json);
    }

    [Fact]
    public async Task WatchSeesChangesMadeThroughTheAdmin()
    {
        using IStoreListener listener = admin.Watch("w/");
        await admin.Set("w/a", "1");
        await admin.Set("other", "2");

        StoreChangeEvent? change = await listener.Next().AsTask().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("w/a", change!.Key);
        Assert.Equal("ctrl", change.Writer);
    }

    [Fact]
    public async Task StorageListGroupsNamesByArea()
    {
        await admin.Set("app/Todos/state/items", "[]");
        await admin.Set("app/Todos/state/count", "1");
        await admin.Set("app/Todos/rejected/old", "1");
        await admin.Set("app/Todos/storage/theme", "1");
        await admin.Set("app/Other/state/x", "1");

        JsonObject result = await admin.StorageList("Todos");

        Assert.Equal(["count", "items"], result["states"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal(["old"], result["rejected"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal(["theme"], result["storage"]!.AsArray().Select(name => name!.GetValue<string>()));
    }

    [Fact]
    public async Task StorageShowOfAnUnsavedStateIsNotFound()
    {
        JsonObject result = await admin.StorageShow("Todos", "none");

        Assert.False(result["found"]!.GetValue<bool>());
        Assert.Null(result["rejected"]);
    }

    [Fact]
    public async Task StorageResetReportsWhetherAnythingWasRemoved()
    {
        await admin.Set("app/Todos/rejected/old", "1");

        Assert.True(await admin.StorageReset("Todos", "old"));
        Assert.False(await admin.StorageReset("Todos", "old"));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a/b")]
    [InlineData("")]
    [InlineData("bad name")]
    public async Task StorageRejectsBadApplicationNames(string application)
    {
        await Assert.ThrowsAsync<ScriptException>(async () => await admin.StorageList(application));
        await Assert.ThrowsAsync<ScriptException>(async () => await admin.StorageExport(application));
    }

    [Fact]
    public async Task StorageRejectsBadStateNames()
    {
        await Assert.ThrowsAsync<ScriptException>(async () => await admin.StorageShow("Todos", "../x"));
        await Assert.ThrowsAsync<ScriptException>(async () => await admin.StorageReset("Todos", "a/b"));
    }

    [Fact]
    public async Task StorageExportHasAllThreeAreas()
    {
        JsonObject result = await admin.StorageExport("Todos");

        Assert.Equal("Todos", result["application"]!.GetValue<string>());
        Assert.NotNull(result["states"]);
        Assert.NotNull(result["rejected"]);
        Assert.NotNull(result["storage"]);
    }
}
