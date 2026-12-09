#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

public sealed class CliStoreIntegrationTests : IDisposable
{
    private readonly CliHarness cli = new();

    public void Dispose()
        => cli.Dispose();

    [Fact]
    public async Task SetGetListRemoveRoundTripOnTheMachineStore()
    {
        CliResult set = await cli.Run("store", "set", "theme", "{\"dark\":true}");
        CliResult get = await cli.Run("store", "get", "theme");
        CliResult list = await cli.Run("store", "list");
        CliResult removed = await cli.Run("store", "remove", "theme");
        CliResult after = await cli.Run("store", "get", "theme");

        Assert.Equal(0, set.Exit);
        Assert.Equal("<untrusted>{\"dark\":true}</untrusted>" + Environment.NewLine, get.Output);
        Assert.Equal("theme = <untrusted>{\"dark\":true}</untrusted>" + Environment.NewLine, list.Output);
        Assert.Equal(0, removed.Exit);
        Assert.Equal(1, after.Exit);
    }

    [Fact]
    public async Task TheStoreFileIsPerRuntimeAndPrivate()
    {
        await cli.Run("store", "set", "k", "1");
        await cli.Run("--runtime", "agent", "store", "set", "k", "2");

        CliResult defaultValue = await cli.Run("store", "get", "k");
        CliResult agentValue = await cli.Run("--runtime", "agent", "store", "get", "k");

        Assert.Equal("<untrusted>1</untrusted>" + Environment.NewLine, defaultValue.Output);
        Assert.Equal("<untrusted>2</untrusted>" + Environment.NewLine, agentValue.Output);
        string file = Path.Combine(cli.Folder.Path, "home", ".local", "share", "ctrl", "store", "default.db");
        Assert.True(File.Exists(file));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
    }

    [Fact]
    public async Task ListFiltersByPrefix()
    {
        await cli.Run("store", "set", "a/x", "1");
        await cli.Run("store", "set", "a/y", "2");
        await cli.Run("store", "set", "b/z", "3");

        CliResult result = await cli.Run("store", "list", "a/");

        Assert.Equal($"a/x = <untrusted>1</untrusted>{Environment.NewLine}a/y = <untrusted>2</untrusted>{Environment.NewLine}", result.Output);
    }

    [Fact]
    public async Task ExportThenImportRestoresTheValues()
    {
        await cli.Run("store", "set", "a/x", "[1,2]");
        await cli.Run("store", "set", "a/y", "\"s\"");
        CliResult export = await cli.Run("store", "export", "a/");
        string file = cli.Write("export.json", export.Output);
        await cli.Run("store", "remove", "a/x");
        await cli.Run("store", "remove", "a/y");

        CliResult import = await cli.Run("store", "import", file);

        Assert.Equal(0, import.Exit);
        Assert.Contains("imported 2 keys", import.Output);
        Assert.Equal("<untrusted>[1,2]</untrusted>" + Environment.NewLine, (await cli.Run("store", "get", "a/x")).Output);
    }

    [Fact]
    public async Task ImportFromStandardInput()
    {
        CliResult import = await cli.RunWithInput("{\"k\":5}", "store", "import", "-");

        Assert.Equal(0, import.Exit);
        Assert.Equal("<untrusted>5</untrusted>" + Environment.NewLine, (await cli.Run("store", "get", "k")).Output);
    }

    [Fact]
    public async Task InvalidJsonIsRejected()
    {
        CliResult result = await cli.Run("store", "set", "k", "{bad");

        Assert.Equal(1, result.Exit);
        Assert.Contains("not valid JSON", result.Error);
    }

    [Fact]
    public async Task InvalidKeysAreRejected()
    {
        CliResult result = await cli.Run("store", "set", "bad key", "1");

        Assert.Equal(1, result.Exit);
        Assert.Contains("must be segments", result.Error);
    }

    [Fact]
    public async Task GetJsonFormatHasTheKeyAndValue()
    {
        await cli.Run("store", "set", "k", "{\"a\":[1]}");

        CliResult result = await cli.Run("store", "get", "k", "--json");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.Equal("k", json["key"]!.GetValue<string>());
        Assert.Equal(1, json["value"]!["a"]![0]!.GetValue<int>());
        Assert.True(json["untrusted"]!.GetValue<bool>());
    }

    [Fact]
    public async Task WatchPrintsChangesMadeByAnotherProcess()
    {
        await cli.Run("store", "set", "w/a", "1");
        using CancellationTokenSource cancellation = new(TimeSpan.FromSeconds(8));
        StringWriter output = new();
        Task<int> watch = new ICommandLine.Factory().Create("1", cli.Environment, new CliServiceOverrides { Folders = cli.Folders }).Run(["store", "watch", "w/"], new CommandStreams { Output = output, Error = new StringWriter(), Input = new StringReader(string.Empty) }, cancellation.Token).AsTask();

        for (int value = 2; !output.ToString().Contains("set w/a = ", StringComparison.Ordinal) && !cancellation.IsCancellationRequested; value++)
        {
            await cli.Run("store", "set", "w/a", value.ToString(CultureInfo.InvariantCulture));
            await Task.Delay(300);
        }

        await cli.Run("store", "set", "w/b", "3");
        await WaitFor(output, "set w/b = 3", cancellation);
        await cli.Run("store", "remove", "w/a");
        await WaitFor(output, "remove w/a", cancellation);
        await cancellation.CancelAsync();
        Assert.Equal(0, await watch);
        string text = output.ToString();
        Assert.Contains("set w/a = ", text);
        Assert.Contains("set w/b = 3", text);
        Assert.Contains("remove w/a", text);
    }

    [Fact]
    public async Task StorageShowsWhatAnApplicationSaved()
    {
        await cli.Run("store", "set", "app/Todos/state/items", "[\"a\"]");
        await cli.Run("store", "set", "app/Todos/rejected/count", "\"old\"");

        CliResult list = await cli.Run("storage", "Todos");
        CliResult show = await cli.Run("storage", "Todos", "show", "items");
        CliResult rejected = await cli.Run("storage", "Todos", "show", "count");

        Assert.Equal($"states items{Environment.NewLine}rejected count{Environment.NewLine}", list.Output);
        Assert.Equal($"items = <untrusted>[\"a\"]</untrusted>{Environment.NewLine}", show.Output);
        Assert.Contains("rejected count = <untrusted>\"old\"</untrusted>", rejected.Output);
    }

    [Fact]
    public async Task StorageResetRemovesTheSavedValue()
    {
        await cli.Run("store", "set", "app/Todos/state/items", "[1]");

        CliResult reset = await cli.Run("storage", "Todos", "reset", "items");
        CliResult show = await cli.Run("storage", "Todos", "show", "items");

        Assert.Equal(0, reset.Exit);
        Assert.Equal(1, show.Exit);
    }

    [Fact]
    public async Task StorageExportCollectsEverything()
    {
        await cli.Run("store", "set", "app/Todos/state/items", "[1]");
        await cli.Run("store", "set", "app/Todos/storage/theme", "\"dark\"");

        CliResult export = await cli.Run("storage", "Todos", "export");

        JsonNode json = JsonNode.Parse(export.Output)!;
        Assert.Equal(1, json["states"]!["items"]![0]!.GetValue<int>());
        Assert.Equal("dark", json["storage"]!["theme"]!.GetValue<string>());
    }

    [Fact]
    public async Task StorageIsPerRuntimeUnlessShared()
    {
        await cli.Run("store", "set", "app/Todos/state/items", "[1]");

        CliResult agent = await cli.Run("--runtime", "agent", "storage", "Todos", "show", "items");
        CliResult shared = await cli.Run("--runtime", "agent", "--shared-storage", "storage", "Todos", "show", "items");

        Assert.Equal(1, agent.Exit);
        Assert.Equal(0, shared.Exit);
    }

    [Fact]
    public async Task StorageRejectsPathLikeApplicationNames()
    {
        CliResult result = await cli.Run("storage", "../etc");

        Assert.Equal(1, result.Exit);
        Assert.Contains("not a valid application or state name", result.Error);
    }

    private async Task WaitFor(StringWriter output, string text, CancellationTokenSource cancellation)
    {
        while (!output.ToString().Contains(text, StringComparison.Ordinal) && !cancellation.IsCancellationRequested)
        {
            await Task.Delay(50);
        }
    }
}
