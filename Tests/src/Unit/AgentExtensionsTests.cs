namespace Markwardt.AutoSystem.Tests;

public sealed class AgentExtensionsTests : IDisposable
{
    private readonly TempFolder folder = new();

    private AutoSystemPaths Paths => new() { DataDirectory = folder.Path, SetupDirectory = folder.Path, CompositorSocket = folder.File("socket") };

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task NothingIsAddedWithoutFiles()
    {
        AgentExtensions extensions = new(Paths, new ProcessRunner());

        Assert.Equal(string.Empty, await extensions.Instructions());
        Assert.Empty(await extensions.Tools());
    }

    [Fact]
    public async Task InstructionsAndToolsAreReadAndABrokenFileIsLeftOut()
    {
        string tools = Path.Combine(Paths.ExtensionDirectory, "tools");
        Directory.CreateDirectory(tools);
        File.WriteAllText(Path.Combine(Paths.ExtensionDirectory, "instructions.md"), "Say hello first.\n");
        File.WriteAllText(Path.Combine(tools, "echo.json"), """{"description":"Repeats the input.","command":["cat"],"input":{"type":"object","properties":{"text":{"type":"string"}}}}""");
        File.WriteAllText(Path.Combine(tools, "broken.json"), "{ nothing");
        File.WriteAllText(Path.Combine(tools, "incomplete.json"), """{"description":"No command."}""");
        AgentExtensions extensions = new(Paths, new ProcessRunner());

        Assert.Equal("Say hello first.", await extensions.Instructions());
        PromptTool tool = Assert.Single(await extensions.Tools());
        Assert.Equal("custom_echo", tool.Name);
        Assert.Contains("hi", await tool.Handler(JsonDocument.Parse("""{"text":"hi"}""").RootElement, CancellationToken.None));
    }

    [Fact]
    public async Task TheDesktopVariablesAreTakenFromTheFileOfTheCompositor()
    {
        string file = folder.File("desktop.env");
        await new DesktopEnvironment(file).Apply();
        File.WriteAllText(file, "AUTOSYS_THUMB_DIR=/run/thumbs\nPATH=/nowhere\n");
        string? path = Environment.GetEnvironmentVariable("PATH");

        await new DesktopEnvironment(file).Apply();

        Assert.Equal("/run/thumbs", Environment.GetEnvironmentVariable("AUTOSYS_THUMB_DIR"));
        Assert.Equal(path, Environment.GetEnvironmentVariable("PATH"));
        Environment.SetEnvironmentVariable("AUTOSYS_THUMB_DIR", null);
    }

    [Fact]
    public async Task TheStampChangesWithTheInstructionsAndTheTools()
    {
        AgentExtensions extensions = new(Paths, Mock.Of<IProcessRunner>());
        List<string> stamps = [await extensions.Stamp()];
        Directory.CreateDirectory(Path.Combine(Paths.ExtensionDirectory, "tools"));
        await File.WriteAllTextAsync(Path.Combine(Paths.ExtensionDirectory, "instructions.md"), "be brief");
        stamps.Add(await extensions.Stamp());
        await File.WriteAllTextAsync(Path.Combine(Paths.ExtensionDirectory, "tools", "a.json"), "{}");
        stamps.Add(await extensions.Stamp());
        await File.WriteAllTextAsync(Path.Combine(Paths.ExtensionDirectory, "tools", "a.json"), """{"command":["x"]}""");
        stamps.Add(await extensions.Stamp());

        Assert.Equal(4, stamps.Distinct().Count());
        Assert.Equal(stamps[^1], await extensions.Stamp());
    }
}
