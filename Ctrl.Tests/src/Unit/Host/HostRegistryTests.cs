namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class HostRegistryTests : IDisposable
{
    private readonly HostFixture fixture = new();

    public void Dispose()
        => fixture.Dispose();

    [Fact]
    public void HostLibrariesRegisterWithoutClashingWithTheCoreLibraries()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        CoreLibraries core = new(new ValueOperations(registry), new SystemClock(), fixture.Services.Output, fixture.Services.PathContext);
        core.Register(registry);
        fixture.Services.Libraries.Register(registry);
        Assert.NotNull(registry.FindFunction("Process", "Run"));
        Assert.NotNull(registry.FindFunction("Json", "ReadFile"));
        Assert.NotNull(registry.FindFunction("Json", "Parse"));
    }

    [Theory]
    [InlineData("FileSystem", "ReadText", "ReadFiles")]
    [InlineData("FileSystem", "WriteText", "WriteFiles")]
    [InlineData("FileSystem", "Watch", "ReadFiles")]
    [InlineData("Process", "Run", "Shell")]
    [InlineData("Process", "Start", "Shell")]
    [InlineData("Http", "Get", "Network")]
    [InlineData("Http", "Download", "Network")]
    [InlineData("Database", "Open", "ReadFiles")]
    [InlineData("DataStore", "Get", "ReadStore")]
    [InlineData("DataStore", "Set", "WriteStore")]
    [InlineData("DataStore", "Update", "WriteStore")]
    [InlineData("System", "Processes", "ReadProcesses")]
    [InlineData("System", "SendSignal", "Shell")]
    [InlineData("System", "PowerOff", "Power")]
    [InlineData("System", "Open", "Shell")]
    [InlineData("Environment", "GetAll", "Environment")]
    [InlineData("Hash", "ComputeFile", "ReadFiles")]
    [InlineData("Yaml", "WriteFile", "WriteFiles")]
    public void FunctionsCarryTheirRequiredPermission(string owner, string name, string permission)
        => Assert.Equal(permission, fixture.Registry.FindFunction(owner, name)!.Permission);

    [Theory]
    [InlineData("Storage", "Get")]
    [InlineData("Console", "ReadLine")]
    [InlineData("Log", "Warning")]
    [InlineData("System", "Memory")]
    [InlineData("Process", "FindExecutable")]
    public void FunctionsWithoutPermissionAreAnnotatedWithNone(string owner, string name)
        => Assert.Null(fixture.Registry.FindFunction(owner, name)!.Permission);

    [Fact]
    public void SignaturesMatchTheLibrarySpecification()
    {
        Assert.Equal("FileSystem.Copy(source, destination, overwrite = false, exclude = [])", fixture.Registry.FindFunction("FileSystem", "Copy")!.Signature);
        Assert.Equal("DataStore.Update(key, transform, default = null)", fixture.Registry.FindFunction("DataStore", "Update")!.Signature);
        Assert.Equal("FileSystem.Glob(pattern, baseDirectory = null, includeDirectories = false)", fixture.Registry.FindFunction("FileSystem", "Glob")!.Signature);
        Assert.Equal("Http.GetJson(url, headers = null, query = null, timeout = 30Seconds, allowLocal = false, maximumBytes = 64000000)", fixture.Registry.FindFunction("Http", "GetJson")!.Signature);
        Assert.Equal("Http.Download(url, path, headers = null, timeout = null, overwrite = false, maximumBytes = 1000000000, allowLocal = false)", fixture.Registry.FindFunction("Http", "Download")!.Signature);
        Assert.Equal("Process.Kill(signalToSend = Signal.Terminate)", fixture.Registry.FindMethod("Process", "Kill")!.Signature.Replace("Process.Kill", "Process.Kill"));
    }
}
