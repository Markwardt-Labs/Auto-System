namespace Markwardt.AutoSystem.Tests;

public sealed class SetupTests
{
    private static AutoSystemPaths Paths(TempFolder folder)
        => new() { DataDirectory = folder.File("data"), SetupDirectory = folder.File("setup"), CompositorSocket = folder.File("sock") };

    private static void WriteSteps(TempFolder folder, params (string File, string Title)[] steps)
    {
        Directory.CreateDirectory(folder.File("setup"));
        foreach ((string file, string title) in steps)
        {
            File.WriteAllText(folder.File("setup/" + file), $"# {title}\n\nDo the {title} thing.\n");
        }
    }

    private readonly Mock<IProcessRunner> runner = new();

    [Fact]
    public async Task InstructionsLoadInFileOrderWithTitles()
    {
        using TempFolder folder = new();
        WriteSteps(folder, ("02-b.md", "Second"), ("01-a.md", "First"));
        IReadOnlyList<SetupInstruction> steps = await new SetupInstructions(Paths(folder)).Load();
        Assert.Equal(["01-a", "02-b"], steps.Select(s => s.Id));
        Assert.Equal(["First", "Second"], steps.Select(s => s.Title));
    }

    [Fact]
    public async Task MissingInstructionFolderGivesNoSteps()
    {
        using TempFolder folder = new();
        Assert.Empty(await new SetupInstructions(Paths(folder)).Load());
    }

    [Fact]
    public async Task RunWalksEveryStepAndRecordsProgress()
    {
        using TempFolder folder = new();
        WriteSteps(folder, ("01-a.md", "First"), ("02-b.md", "Second"));
        SetupStateStore store = new(Paths(folder));
        SetupOrchestrator orchestrator = new(new SetupInstructions(Paths(folder)), store, runner.Object, new ProgressEstimator(TimeProvider.System));
        List<SetupProgress> progress = [];
        orchestrator.Progress += progress.Add;
        FakePromptSession session = new();
        session.Reply(new StepResult(true, "first done", false)).Reply(new StepResult(true, "second done", false));

        SetupOutcome outcome = await orchestrator.Run(session);

        Assert.Equal(SetupOutcome.Completed, outcome);
        SetupState state = await store.Load();
        Assert.True(state.Complete);
        Assert.Equal(["01-a", "02-b"], state.CompletedSteps);
        Assert.Equal(session.Id, state.SessionId);
        Assert.Equal([SetupPhase.Started, SetupPhase.Succeeded, SetupPhase.Started, SetupPhase.Succeeded], progress.Select(p => p.Phase));
        Assert.Contains("Setup step 1/2: First", session.Prompts[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARebootRequestStopsTheRunAndResumesAtTheNextStep()
    {
        using TempFolder folder = new();
        WriteSteps(folder, ("01-a.md", "First"), ("02-b.md", "Second"));
        SetupStateStore store = new(Paths(folder));
        SetupOrchestrator orchestrator = new(new SetupInstructions(Paths(folder)), store, runner.Object, new ProgressEstimator(TimeProvider.System));

        FakePromptSession first = new();
        first.Reply(new StepResult(true, "needs restart", true));
        Assert.Equal(SetupOutcome.RebootRequired, await orchestrator.Run(first));
        Assert.True((await store.Load()).RebootPending);

        FakePromptSession second = new();
        second.Reply(new StepResult(true, "ok", false));
        Assert.Equal(SetupOutcome.Completed, await orchestrator.Run(second));
        Assert.Single(second.Prompts);
        Assert.Contains("Second", second.Prompts[0].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AFailedStepIsRetriedOnceAndThenReported()
    {
        using TempFolder folder = new();
        WriteSteps(folder, ("01-a.md", "First"), ("02-b.md", "Second"));
        SetupStateStore store = new(Paths(folder));
        SetupOrchestrator orchestrator = new(new SetupInstructions(Paths(folder)), store, runner.Object, new ProgressEstimator(TimeProvider.System), attempts: 2);
        FakePromptSession session = new();
        session.Reply(new StepResult(false, "network down", false)).Reply(new StepResult(false, "still down", false));

        SetupOutcome outcome = await orchestrator.Run(session);

        Assert.Equal(SetupOutcome.Failed, outcome);
        SetupState state = await store.Load();
        Assert.False(state.Complete);
        Assert.Equal("01-a", state.FailedStep);
        Assert.Equal("still down", state.FailureSummary);
        Assert.Equal(2, session.Prompts.Count);
        Assert.Contains("network down", session.Prompts[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InstructionsReadTheEstimateAndTellScriptsFromAgentSteps()
    {
        using TempFolder folder = new();
        Directory.CreateDirectory(folder.File("setup"));
        File.WriteAllText(folder.File("setup/01-a.sh"), "#!/bin/bash\n# Install things\n# Estimate: 25\necho hi\n");
        File.WriteAllText(folder.File("setup/02-b.md"), "# Look around\n\nEstimate: 90\n\nDo it.\n");
        IReadOnlyList<SetupInstruction> steps = await new SetupInstructions(Paths(folder)).Load();
        Assert.Equal(["Install things", "Look around"], steps.Select(s => s.Title));
        Assert.Equal([25.0, 90.0], steps.Select(s => s.Seconds));
        Assert.NotNull(steps[0].File);
        Assert.Null(steps[1].File);
        Assert.DoesNotContain("Estimate", steps[1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AScriptStepRunsWithoutTheAgentAndReportsItsProgressLines()
    {
        using TempFolder folder = new();
        Directory.CreateDirectory(folder.File("setup"));
        File.WriteAllText(folder.File("setup/01-a.sh"), "# Install things\n");
        runner.Setup(r => r.Run("sudo", It.Is<IEnumerable<string>>(a => a.Contains(folder.File("setup/01-a.sh"))), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, _, options, _) =>
            {
                options!.OnLine!("@progress 40 Installing tools");
                options.OnLine("Reading package lists");
            })
            .ReturnsAsync(new ProcessResult(0, string.Empty, string.Empty));
        SetupOrchestrator orchestrator = new(new SetupInstructions(Paths(folder)), new SetupStateStore(Paths(folder)), runner.Object, new ProgressEstimator(TimeProvider.System));
        List<SetupProgress> progress = [];
        orchestrator.Progress += progress.Add;
        FakePromptSession session = new();

        Assert.Equal(SetupOutcome.Completed, await orchestrator.Run(session));

        Assert.Empty(session.Prompts);
        Assert.Contains(progress, p => p.Phase == SetupPhase.Working && p.Activity == "Installing tools");
        Assert.Contains(progress, p => p.Output == "Reading package lists");
        Assert.Equal(100, orchestrator.Percent);
    }

    [Fact]
    public async Task AFailingScriptStepIsReportedWithItsLastLine()
    {
        using TempFolder folder = new();
        Directory.CreateDirectory(folder.File("setup"));
        File.WriteAllText(folder.File("setup/01-a.sh"), "# Install things\n");
        runner.Setup(r => r.Run("sudo", It.IsAny<IEnumerable<string>>(), It.IsAny<ProcessOptions>(), It.IsAny<CancellationToken>()))
            .Callback<string, IEnumerable<string>, ProcessOptions?, CancellationToken>((_, _, options, _) => options!.OnLine!("E: Unable to locate package"))
            .ReturnsAsync(new ProcessResult(100, string.Empty, string.Empty));
        SetupStateStore store = new(Paths(folder));
        SetupOrchestrator orchestrator = new(new SetupInstructions(Paths(folder)), store, runner.Object, new ProgressEstimator(TimeProvider.System));

        Assert.Equal(SetupOutcome.Failed, await orchestrator.Run(new FakePromptSession()));

        Assert.Equal("E: Unable to locate package", (await store.Load()).FailureSummary);
    }

    [Fact]
    public async Task TheReportProgressToolIsOfferedDuringTheRunAndFeedsTheProgress()
    {
        using TempFolder folder = new();
        WriteSteps(folder, ("01-a.md", "First"));
        SetupOrchestrator orchestrator = new(new SetupInstructions(Paths(folder)), new SetupStateStore(Paths(folder)), runner.Object, new ProgressEstimator(TimeProvider.System));
        List<SetupProgress> progress = [];
        orchestrator.Progress += progress.Add;
        FakePromptSession session = new();
        int during = -1;
        session.ReplyWith(_ =>
        {
            PromptTool tool = session.Configuration.Tools.Single(t => t.Name == "report_progress");
            tool.Handler(JsonDocument.Parse("""{"percentDone":50,"activity":"half way"}""").RootElement, CancellationToken.None).GetAwaiter().GetResult();
            during = orchestrator.Percent;
            return [new PromptMessageEvent { Text = JsonSerializer.Serialize(new StepResult(true, "ok", false), new JsonSerializerOptions(JsonSerializerDefaults.Web)) }];
        });

        await orchestrator.Run(session);

        Assert.InRange(during, 40, 60);
        Assert.Contains(progress, p => p.Phase == SetupPhase.Working && p.Activity == "half way");
        Assert.DoesNotContain(session.Configuration.Tools, t => t.Name == "report_progress");
    }

    [Fact]
    public void ProgressLinesAreParsed()
    {
        Assert.Equal("Installing wireplumber", SetupOrchestrator.ParseProgressLine("@progress 65 Installing wireplumber", out double fraction));
        Assert.Equal(0.65, fraction);
        Assert.Null(SetupOrchestrator.ParseProgressLine("Reading package lists", out _));
    }

    [Fact]
    public async Task StateRoundTripsThroughTheJsonStore()
    {
        using TempFolder folder = new();
        SetupStateStore store = new(Paths(folder));
        await store.Save(new SetupState { Complete = true, CompletedSteps = ["a"], SessionId = "s" });
        SetupState loaded = await store.Load();
        Assert.True(loaded.Complete);
        Assert.Equal(["a"], loaded.CompletedSteps);
        Assert.Equal("s", loaded.SessionId);
    }
}
