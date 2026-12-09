namespace Markwardt.AutoSystem.Tests;

public sealed class AgentChoicesTests
{
    [Fact]
    public void CodexStatusReadsTheLoginCommandOutput()
    {
        AgentAuthStatus chatgpt = CodexProvider.ParseStatus(new ProcessResult(0, "Logged in using ChatGPT\n", string.Empty));
        Assert.True(chatgpt.LoggedIn);
        Assert.Equal("ChatGPT", chatgpt.Method);

        AgentAuthStatus key = CodexProvider.ParseStatus(new ProcessResult(0, string.Empty, "Logged in using an API key - sk-***\n"));
        Assert.True(key.LoggedIn);
        Assert.Equal("API key", key.Method);

        Assert.False(CodexProvider.ParseStatus(new ProcessResult(1, "Not logged in\n", string.Empty)).LoggedIn);
        Assert.False(CodexProvider.ParseStatus(new ProcessResult(0, "Not logged in\n", string.Empty)).LoggedIn);
    }

    [Fact]
    public void CodexAndClaudeNeedASignInAndTakeAnApiKey()
    {
        CodexProvider codex = new(Mock.Of<IProcessRunner>());
        ClaudeProvider claude = new(Mock.Of<IProcessRunner>());
        Assert.True(codex.RequiresSignIn);
        Assert.True(claude.RequiresSignIn);
        Assert.Equal("sk-...", codex.ApiKeyHint);
        Assert.Equal("sk-ant-...", claude.ApiKeyHint);
        Assert.NotEqual(codex.Badge, claude.Badge);
        Assert.EndsWith(Path.Combine(".codex", "AGENTS.md"), codex.GlobalInstructionsFile, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CodexInstallsFromTheReleaseAndReportsItsProgress()
    {
        Mock<IProcessRunner> runner = new();
        List<string> lines = [];
        string? script = null;
        runner.Setup(r => r.Run("bash", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, a, options, _) =>
            {
                script = a.Last();
                options!.OnLine!("@progress 50 Downloading Codex");
            })
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));

        await new CodexProvider(runner.Object).Install(lines.Add);

        Assert.Contains("github.com/openai/codex/releases/latest/download/codex-$target.tar.gz", script, StringComparison.Ordinal);
        Assert.Contains("@progress", script, StringComparison.Ordinal);
    }

    [Fact]
    public void GemmaLeadsTheLocalModelsAndTheRecommendationFollowsTheMemory()
    {
        Assert.Equal("Gemma 4", LocalModel.DefaultFamily);
        Assert.All(LocalModel.All.Take(5), model => Assert.Equal("Gemma 4", model.Family));
        Assert.Equal(LocalModel.All.Count, LocalModel.All.Select(model => model.Model).Distinct().Count());
        Assert.Contains(LocalModel.All, model => model.Family != "Gemma 4");
        long gigabyte = 1L << 30;
        Assert.Equal("gemma4:e2b", LocalModel.Recommend(0).Model);
        Assert.Equal("gemma4:e2b", LocalModel.Recommend(4 * gigabyte).Model);
        Assert.Equal("gemma4:e2b", LocalModel.Recommend(8 * gigabyte).Model);
        Assert.Equal("gemma4:e4b", LocalModel.Recommend(12 * gigabyte).Model);
        Assert.Equal("gemma4:12b", LocalModel.Recommend(15 * gigabyte).Model);
        Assert.Equal("gemma4:12b", LocalModel.Recommend(16 * gigabyte).Model);
        Assert.Equal("gemma4:12b", LocalModel.Recommend(24 * gigabyte).Model);
        Assert.Equal("gemma4:26b", LocalModel.Recommend(31 * gigabyte).Model);
        Assert.Equal("gemma4:26b", LocalModel.Recommend(32 * gigabyte).Model);
        Assert.Equal("gemma4:26b", LocalModel.Recommend(35 * gigabyte).Model);
        Assert.Equal("gemma4:31b", LocalModel.Recommend(40 * gigabyte).Model);
        Assert.Equal("gemma4:31b", LocalModel.Recommend(64 * gigabyte).Model);
    }

    [Fact]
    public void EveryProviderNamesItsPreferredModelWithoutListingAnyModel()
    {
        Assert.Equal("sonnet", new ClaudeProvider(Mock.Of<IProcessRunner>()).DefaultModel);
        Assert.Null(new CodexProvider(Mock.Of<IProcessRunner>()).DefaultModel);
        Assert.Equal("ollama/gemma4:e4b", new LocalProvider(Mock.Of<IProcessRunner>(), Mock.Of<IOllama>(), LocalModel.All[1]).DefaultModel);
        Assert.Empty(new ClaudeProvider(Mock.Of<IProcessRunner>()).DownloadableModels);
        Assert.Empty(new CodexProvider(Mock.Of<IProcessRunner>()).DownloadableModels);
        Assert.Empty(new ClaudeProvider(Mock.Of<IProcessRunner>()).PreferredSettings);
    }

    [Fact]
    public void TheLocalProviderCanDownloadEveryLocalModelAndMarksTheOneThatSuitsTheComputer()
    {
        LocalProvider local = new(Mock.Of<IProcessRunner>(), Mock.Of<IOllama>(), LocalModel.All[1]);
        Assert.Equal(LocalModel.All.Count, local.DownloadableModels.Count);
        Assert.All(local.DownloadableModels, model => Assert.StartsWith("ollama/", model.Id, StringComparison.Ordinal));
        PromptModel suits = local.DownloadableModels.Single(model => model.Id == local.DefaultModel);
        Assert.Equal("Gemma 4 E4B", suits.Name);
        Assert.Contains("Suits this computer", suits.Description, StringComparison.Ordinal);
        Assert.DoesNotContain(local.DownloadableModels.Where(model => model.Id != local.DefaultModel), model => model.Description!.Contains("Suits this computer", StringComparison.Ordinal));
        Assert.Contains("6.6 GB", suits.Description, StringComparison.Ordinal);
        Assert.Contains("12 GB of memory or more", suits.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void TheLocalProviderPrefersAContextWindowTheAgentCanWorkIn()
    {
        LocalProvider local = new(Mock.Of<IProcessRunner>(), Mock.Of<IOllama>(), LocalModel.All[1]);

        Assert.Equal("32768", local.PreferredSettings["context"]);
    }

    [Fact]
    public void ALocalProviderNeedsNoSignIn()
    {
        LocalProvider local = new(Mock.Of<IProcessRunner>(), Mock.Of<IOllama>(), LocalModel.All[1]);
        Assert.Equal("local", local.Id);
        Assert.False(local.RequiresSignIn);
        Assert.Null(local.SignInCommand);
        Assert.Throws<NotSupportedException>(() => local.BeginLogin());
    }

    [Fact]
    public void TheCloudProvidersSayHowToSignInFromATerminal()
    {
        Assert.Equal("claude auth login", new ClaudeProvider(Mock.Of<IProcessRunner>()).SignInCommand);
        Assert.Equal("codex login", new CodexProvider(Mock.Of<IProcessRunner>()).SignInCommand);
    }

    [Fact]
    public async Task TheCloudProvidersAlwaysHaveTheirModels()
    {
        Assert.True(await new ClaudeProvider(Mock.Of<IProcessRunner>()).HasModel("anything"));
        Assert.True(await new CodexProvider(Mock.Of<IProcessRunner>()).PrepareModel("anything", _ => { }));
    }

    [Fact]
    public async Task ALocalProviderInstallsOnlyItsToolsAndReportsTheProgress()
    {
        Mock<IProcessRunner> runner = new();
        string? script = null;
        runner.Setup(r => r.Run("bash", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, a, _, _) => script = a.Last())
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));
        Mock<IOllama> ollama = new();
        ollama.Setup(o => o.IsRunning(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        List<string> lines = [];

        await new LocalProvider(runner.Object, ollama.Object, LocalModel.All[0], TimeSpan.Zero).Install(lines.Add);

        Assert.Contains("OLLAMA_CONTEXT_LENGTH=32768", script, StringComparison.Ordinal);
        Assert.Equal("@progress 100 Done", lines[^1]);
        ollama.Verify(o => o.Pull(It.IsAny<string>(), It.IsAny<Action<double>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ALocalModelIsDownloadedWithProgress()
    {
        Mock<IOllama> ollama = new();
        bool downloaded = false;
        ollama.Setup(o => o.HasModel("gemma4:e2b", It.IsAny<CancellationToken>())).ReturnsAsync(() => downloaded);
        ollama.Setup(o => o.Pull("gemma4:e2b", It.IsAny<Action<double>>(), It.IsAny<CancellationToken>()))
            .Callback<string, Action<double>, CancellationToken>((_, progress, _) =>
            {
                progress(0.5);
                progress(1);
                downloaded = true;
            })
            .Returns(Task.CompletedTask);
        List<string> lines = [];

        bool result = await new LocalProvider(Mock.Of<IProcessRunner>(), ollama.Object, LocalModel.All[0], TimeSpan.Zero).PrepareModel("ollama/gemma4:e2b", lines.Add);

        Assert.True(result);
        Assert.Contains("@progress 50 Downloading gemma4:e2b", lines);
        Assert.Contains("@progress 99 Downloading gemma4:e2b", lines);
        Assert.Equal("@progress 100 Done", lines[^1]);
    }

    [Fact]
    public async Task AModelThatIsAlreadyThereIsNotDownloadedAgain()
    {
        Mock<IOllama> ollama = new();
        ollama.Setup(o => o.HasModel("qwen2.5:7b", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        LocalProvider local = new(Mock.Of<IProcessRunner>(), ollama.Object, LocalModel.All[0], TimeSpan.Zero);

        Assert.True(await local.HasModel("ollama/qwen2.5:7b"));
        Assert.True(await local.PrepareModel("ollama/qwen2.5:7b", _ => { }));
        ollama.Verify(o => o.Pull(It.IsAny<string>(), It.IsAny<Action<double>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task AFailedDownloadIsReported()
    {
        Mock<IOllama> ollama = new();
        ollama.Setup(o => o.HasModel(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);
        ollama.Setup(o => o.Pull(It.IsAny<string>(), It.IsAny<Action<double>>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("no space"));
        List<string> lines = [];

        bool result = await new LocalProvider(Mock.Of<IProcessRunner>(), ollama.Object, LocalModel.All[0], TimeSpan.Zero).PrepareModel("ollama/gemma4:e2b", lines.Add);

        Assert.False(result);
        Assert.Contains(lines, line => line.Contains("no space", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFailedToolInstallIsReported()
    {
        Mock<IProcessRunner> runner = new();
        runner.Setup(r => r.Run("bash", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>())).ReturnsAsync(new ProcessResult(1, string.Empty, "boom"));

        Assert.False(await new LocalProvider(runner.Object, Mock.Of<IOllama>(), LocalModel.All[0], TimeSpan.Zero).Install(_ => { }));
    }

    [Fact]
    public async Task TheModelServerReportsWhichModelsAreDownloaded()
    {
        using HttpClient http = new(new FakeHandler(request => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("""{"models":[{"name":"qwen2.5:7b"}]}""") }));
        Ollama ollama = new(http);
        Assert.True(await ollama.HasModel("qwen2.5:7b"));
        Assert.False(await ollama.HasModel("gemma4:e2b"));

        using HttpClient down = new(new FakeHandler(_ => throw new HttpRequestException("refused")));
        Assert.False(await new Ollama(down).HasModel("qwen2.5:7b"));
    }

    [Fact]
    public async Task TheModelServerTellsWhetherItIsRunning()
    {
        using HttpClient up = new(new FakeHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("""{"version":"0.1"}""") }));
        Assert.True(await new Ollama(up).IsRunning());

        using HttpClient down = new(new FakeHandler(_ => throw new HttpRequestException("refused")));
        Assert.False(await new Ollama(down).IsRunning());
    }

    [Fact]
    public async Task ADownloadReportsTheShareOfAllLayersThatArrived()
    {
        string body = """
            {"status":"pulling manifest"}
            {"status":"pulling a","digest":"a","total":800,"completed":200}
            {"status":"pulling a","digest":"a","total":800,"completed":800}
            {"status":"pulling b","digest":"b","total":200,"completed":100}
            {"status":"success"}
            """;
        using HttpClient http = new(new FakeHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent(body) }));
        List<double> seen = [];

        await new Ollama(http).Pull("m", seen.Add);

        Assert.Equal(0.25, seen[0], 3);
        Assert.Equal(1.0, seen[1], 3);
        Assert.Equal(0.9, seen[2], 3);
        Assert.Equal(1.0, seen[^1]);
    }

    [Fact]
    public async Task ADownloadErrorFromTheServerIsRaised()
    {
        using HttpClient http = new(new FakeHandler(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("""{"error":"pull model manifest: file does not exist"}""") }));
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() => new Ollama(http).Pull("nope", _ => { }));
        Assert.Contains("does not exist", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MemoryIsReadFromTheKernelsInformation()
    {
        using TempFolder folder = new();
        File.WriteAllText(folder.File("meminfo"), "MemTotal:       16384000 kB\nMemFree:        1000 kB\n");
        Assert.Equal(16384000L * 1024, new SystemMemory(folder.File("meminfo")).TotalBytes);
        Assert.Equal(0, new SystemMemory(folder.File("missing")).TotalBytes);
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
            => Task.FromResult(respond(request));
    }
}
