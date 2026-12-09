namespace Markwardt.ControlScript.Tests;

/// <summary>
/// Builds the tooling over an in-memory module source and a registry of the core libraries plus a few stub host functions that carry permission annotations.
/// </summary>
internal sealed class ToolingFixture
{
    public ToolingFixture()
    {
        Mock<IClock> clock = new();
        Mock<IOutput> output = new();
        Mock<IPathContext> paths = new();
        paths.SetupGet(item => item.WorkingDirectory).Returns("/app");
        paths.SetupGet(item => item.HomeDirectory).Returns("/home/user");
        Registry = new IBuiltinRegistry.Factory().Create();
        new CoreLibraries(new ValueOperations(Registry), clock.Object, output.Object, paths.Object).Register(Registry);
        new InterpreterLibrary().Register(Registry);
        Registry.Function("Process", "Run(command, ...options)", "Runs a command.", _ => NullValue.Instance, "Shell");
        Registry.Function("Process", "Output(command, ...options)", "Runs a command and returns its output.", _ => NullValue.Instance, "Shell");
        Registry.Function("FileSystem", "ReadText(path)", "Reads a file.", _ => NullValue.Instance, "ReadFiles");
        Registry.Function("FileSystem", "WriteText(path, text)", "Writes a file.", _ => NullValue.Instance, "WriteFiles");
        Registry.Function("Http", "Get(url, ...options)", "Gets a url.", _ => NullValue.Instance, "Network");
        Registry.Function("Desktop", "TypeText(text)", "Types text.", _ => NullValue.Instance, "ControlInput");
        Registry.Function("Desktop", "Notify(title, message = null)", "Shows a notification.", _ => NullValue.Instance);
        Tools = new IToolingServices.Factory().Create(Registry, Source, Catalog.Object);
        Catalog.Setup(item => item.Root(It.IsAny<string>())).Returns("/app");
        Catalog.Setup(item => item.List(It.IsAny<string>(), It.IsAny<CancellationToken>())).Returns<string, CancellationToken>((_, _) => ValueTask.FromResult<IReadOnlyList<string>>([.. Source.Paths.Order(StringComparer.Ordinal)]));
    }

    public ToolingModuleSource Source { get; } = new();

    public Mock<IScriptCatalog> Catalog { get; } = new();

    public IBuiltinRegistry Registry { get; }

    public IToolingServices Tools { get; }

    public async Task<AnalysisResult> Analyze(string text, string path = "/app/Main.ctrl")
        => await Tools.Analyzer.Analyze(path, text);

    public async Task<IReadOnlyList<string>> Codes(string text, string path = "/app/Main.ctrl")
        => [.. (await Analyze(text, path)).Diagnostics.Select(diagnostic => diagnostic.Code)];

    public async Task<IReadOnlyList<Diagnostic>> Diagnostics(string text, string path = "/app/Main.ctrl")
        => (await Analyze(text, path)).Diagnostics;
}
