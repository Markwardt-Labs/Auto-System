namespace Markwardt.ControlScript.Tests;

public sealed class IpcStoreTests
{
    private async Task<(IpcHarness Harness, IStoreAdmin Admin, IIpcClient Client)> Begin()
    {
        IpcHarness harness = await IpcHarness.Start(realStore: true);
        return (harness, harness.RealStore, await harness.Client());
    }

    [Fact]
    public async Task SetThenGetRoundTripsJson()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        await client.Call("store", new JsonObject { ["action"] = "set", ["key"] = "theme", ["value"] = new JsonObject { ["dark"] = true } });
        JsonNode? result = await client.Call("store", new JsonObject { ["action"] = "get", ["key"] = "theme" });

        Assert.True(result!["found"]!.GetValue<bool>());
        Assert.True(result["value"]!["dark"]!.GetValue<bool>());
    }

    [Fact]
    public async Task GetOfAMissingKeyIsNotFound()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        JsonNode? result = await client.Call("store", new JsonObject { ["action"] = "get", ["key"] = "missing" });

        Assert.False(result!["found"]!.GetValue<bool>());
        Assert.Null(result["value"]);
    }

    [Fact]
    public async Task ListFiltersByPrefixAndSorts()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("b/two", "2");
        await admin.Set("b/one", "1");
        await admin.Set("c/three", "3");

        JsonNode? result = await client.Call("store", new JsonObject { ["action"] = "list", ["prefix"] = "b/" });

        Assert.Equal(["b/one", "b/two"], result!["entries"]!.AsArray().Select(entry => entry!["key"]!.GetValue<string>()));
        Assert.Equal(1, result["entries"]![0]!["value"]!.GetValue<int>());
    }

    [Fact]
    public async Task RemoveReportsWhetherTheKeyExisted()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("k", "1");

        JsonNode? first = await client.Call("store", new JsonObject { ["action"] = "remove", ["key"] = "k" });
        JsonNode? second = await client.Call("store", new JsonObject { ["action"] = "remove", ["key"] = "k" });

        Assert.True(first!["removed"]!.GetValue<bool>());
        Assert.False(second!["removed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task ExportThenImportMovesValues()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("a/x", "[1,2]");
        JsonNode? exported = await client.Call("store", new JsonObject { ["action"] = "export", ["prefix"] = "a/" });
        await admin.Remove("a/x");

        JsonNode? imported = await client.Call("store", new JsonObject { ["action"] = "import", ["values"] = exported!["values"]!.DeepClone() });

        Assert.Equal(1, imported!["imported"]!.GetValue<int>());
        Assert.Equal("[1,2]", (await admin.Get("a/x"))!.Json);
    }

    [Fact]
    public async Task ImportWithoutValuesIsInvalidParams()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("store", new JsonObject { ["action"] = "import" }));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public async Task UnknownStoreActionIsInvalidParams()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("store", new JsonObject { ["action"] = "burn" }));

        Assert.Contains("burn", failure.Message);
    }

    [Fact]
    public async Task InvalidKeysAreValueErrors()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("store", new JsonObject { ["action"] = "set", ["key"] = "bad key!", ["value"] = 1 }));

        Assert.Equal("ValueError", failure.Kind);
    }

    [Fact]
    public async Task WatchStreamsChangesUntilUnwatched()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        Channel<JsonObject> notifications = Channel.CreateUnbounded<JsonObject>();
        client.Notified += (method, parameters) =>
        {
            if (method == "store")
            {
                notifications.Writer.TryWrite(parameters);
            }
        };
        JsonNode? watch = await client.Call("store", new JsonObject { ["action"] = "watch", ["prefix"] = "w/" });
        await Task.Delay(100);

        await admin.Set("w/a", "1");
        await admin.Set("other", "2");
        await admin.Remove("w/a");

        JsonObject set = await notifications.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        JsonObject removed = await notifications.Reader.ReadAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("w/a", set["key"]!.GetValue<string>());
        Assert.Equal(1, set["value"]!.GetValue<int>());
        Assert.Equal(watch!["subscription"]!.GetValue<long>(), set["subscription"]!.GetValue<long>());
        Assert.Equal("w/a", removed["key"]!.GetValue<string>());
        Assert.Null(removed["value"]);

        JsonNode? unwatched = await client.Call("store.unwatch", new JsonObject { ["subscription"] = watch["subscription"]!.GetValue<long>() });
        Assert.True(unwatched!["removed"]!.GetValue<bool>());
        await admin.Set("w/b", "3");
        await Task.Delay(200);
        Assert.False(notifications.Reader.TryRead(out JsonObject? extra), extra?.ToJsonString());
    }

    [Fact]
    public async Task StorageListShowsSavedStatesAndRejectedValues()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("app/Todos/state/items", "[1]");
        await admin.Set("app/Todos/rejected/count", "\"x\"");
        await admin.Set("app/Todos/storage/theme", "\"dark\"");

        JsonNode? result = await client.Call("storage", new JsonObject { ["application"] = "Todos" });

        Assert.Equal(["items"], result!["states"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal(["count"], result["rejected"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal(["theme"], result["storage"]!.AsArray().Select(name => name!.GetValue<string>()));
    }

    [Fact]
    public async Task StorageShowReturnsValueAndRejected()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("app/Todos/state/count", "3");
        await admin.Set("app/Todos/rejected/count", "\"old\"");

        JsonNode? result = await client.Call("storage", new JsonObject { ["application"] = "Todos", ["action"] = "show", ["state"] = "count" });

        Assert.True(result!["found"]!.GetValue<bool>());
        Assert.Equal(3, result["value"]!.GetValue<int>());
        Assert.Equal("old", result["rejected"]!.GetValue<string>());
    }

    [Fact]
    public async Task StorageResetRemovesBothValues()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("app/Todos/state/count", "3");
        await admin.Set("app/Todos/rejected/count", "\"old\"");

        JsonNode? result = await client.Call("storage", new JsonObject { ["application"] = "Todos", ["action"] = "reset", ["state"] = "count" });

        Assert.True(result!["reset"]!.GetValue<bool>());
        Assert.Null(await admin.Get("app/Todos/state/count"));
        Assert.Null(await admin.Get("app/Todos/rejected/count"));
    }

    [Fact]
    public async Task StorageExportCollectsAllAreas()
    {
        (IpcHarness harness, IStoreAdmin admin, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;
        await admin.Set("app/Todos/state/items", "[1]");
        await admin.Set("app/Todos/storage/theme", "\"dark\"");

        JsonNode? result = await client.Call("storage", new JsonObject { ["application"] = "Todos", ["action"] = "export" });

        Assert.Equal(1, result!["states"]!["items"]![0]!.GetValue<int>());
        Assert.Equal("dark", result["storage"]!["theme"]!.GetValue<string>());
        Assert.Empty(result["rejected"]!.AsObject());
    }

    [Fact]
    public async Task StorageRejectsBadApplicationNames()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        IpcException failure = await Assert.ThrowsAsync<IpcException>(async () => await client.Call("storage", new JsonObject { ["application"] = "../etc" }));

        Assert.Equal("ValueError", failure.Kind);
    }

    [Fact]
    public async Task StorageUnknownActionIsInvalidParams()
    {
        (IpcHarness harness, IStoreAdmin unused, IIpcClient client) = await Begin();
        await using IpcHarness owner = harness;

        await Assert.ThrowsAsync<IpcException>(async () => await client.Call("storage", new JsonObject { ["application"] = "Todos", ["action"] = "wipe" }));
    }
}
