namespace Markwardt.ControlScript.Tests;

public sealed class AgentsLibraryTests : IDisposable
{
    private readonly AgentsHarness agents = new();

    public void Dispose()
        => agents.Dispose();

    [Fact]
    public async Task TheAgentRosterIsListedAsMapsWithTheDefaultMarked()
    {
        MapValue first = (MapValue)((ListValue)await agents.Run("return Agents.List()")).Items[0];

        Assert.Equal("a1", ((TextValue)first.Get("id")).Text);
        Assert.Equal("claude", ((TextValue)first.Get("providerId")).Text);
        Assert.True(((ConditionValue)first.Get("isDefault")).Value);
    }

    [Fact]
    public async Task AnUnknownAgentIsNull()
    {
        agents.Agents.Setup(item => item.Get("none", It.IsAny<CancellationToken>())).ReturnsAsync((AutoSystem.AgentEntry?)null);

        Assert.IsType<NullValue>(await agents.Run("return Agents.Get(\"none\")"));
    }

    [Fact]
    public async Task SavingAnAgentPassesItToTheStoreAndReturnsItsIdentifier()
    {
        ScriptValue id = await agents.Run("return Agents.Save(Map(id: \"b2\", name: \"Other\", providerId: \"claude\"))");

        Assert.Equal("b2", ((TextValue)id).Text);
        agents.Agents.Verify(item => item.Save(It.Is<AutoSystem.AgentEntry>(entry => entry.Id == "b2" && entry.Name == "Other"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DeletingAnAgentReportsWhatTheStoreSaid()
    {
        agents.Agents.Setup(item => item.Delete("a1", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        Assert.False(((ConditionValue)await agents.Run("return Agents.Delete(\"a1\")")).Value);
    }

    [Fact]
    public async Task ProvidersAreListedWithTheirDetails()
    {
        MapValue provider = (MapValue)((ListValue)await agents.Run("return Providers.List()")).Items.Single();

        Assert.Equal("Claude", ((TextValue)provider.Get("displayName")).Text);
        Assert.Equal("sonnet", ((TextValue)provider.Get("defaultModel")).Text);
    }

    [Fact]
    public async Task ProviderStatusCombinesInstallAndSignIn()
    {
        agents.Credentials.Setup(item => item.IsSignedIn(agents.Provider.Object, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        agents.Credentials.Setup(item => item.GetApiKey("claude", It.IsAny<CancellationToken>())).ReturnsAsync("key");

        MapValue status = (MapValue)await agents.Run("return Providers.Status(\"claude\")");

        Assert.True(((ConditionValue)status.Get("installed")).Value);
        Assert.True(((ConditionValue)status.Get("signedIn")).Value);
        Assert.True(((ConditionValue)status.Get("hasApiKey")).Value);
        Assert.Equal("Max", ((TextValue)status.Get("plan")).Text);
    }

    [Fact]
    public async Task AnUnknownProviderThrowsANotFoundError()
    {
        ScriptValue result = await agents.Run("try\n  Providers.Status(\"nope\")\n  return \"no error\"\ncatch failure\n  return failure.Message");

        Assert.Contains("nope", ((TextValue)result).Text);
    }

    [Fact]
    public async Task SavingAnApiKeyReturnsTheProblemOrNull()
    {
        agents.Credentials.Setup(item => item.SaveApiKey(agents.Provider.Object, "bad", It.IsAny<CancellationToken>())).ReturnsAsync("rejected");
        agents.Credentials.Setup(item => item.SaveApiKey(agents.Provider.Object, "good", It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);

        Assert.Equal("rejected", ((TextValue)await agents.Run("return Providers.SaveApiKey(\"claude\", \"bad\")")).Text);
        Assert.IsType<NullValue>(await agents.Run("return Providers.SaveApiKey(\"claude\", \"good\")"));
    }

    [Fact]
    public async Task QuestionsArePendingUntilTheyAreAnswered()
    {
        Task<string> asked = agents.Questions.Ask("Which one?");

        MapValue pending = (MapValue)((ListValue)await agents.Run("return Questions.Pending()")).Items.Single();
        int id = (int)((IntegerValue)pending.Get("id")).Value;

        Assert.Equal("Which one?", ((TextValue)pending.Get("text")).Text);
        Assert.True(((ConditionValue)await agents.Run($"return Questions.Answer({id}, \"this\")")).Value);
        Assert.Equal("this", await asked);
        Assert.False(((ConditionValue)await agents.Run($"return Questions.Answer({id}, \"again\")")).Value);
    }

    [Fact]
    public async Task QuestionChangesStartWithTheCurrentQuestions()
    {
        MapValue first = (MapValue)await agents.Run("constant changes = Questions.Changes()\nreturn changes.Next()").WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Empty(((ListValue)first.Get("pending")).Items);
    }

    [Fact]
    public async Task SessionsAreListedWithTheirNamesAndCompletion()
    {
        agents.Factory.Setup(item => item.List(It.IsAny<CancellationToken>())).ReturnsAsync([new LiveAi.PromptSessionInfo { Id = "s1", IsStarted = true }]);
        agents.Names.Setup(item => item.Get("s1", It.IsAny<CancellationToken>())).ReturnsAsync("Plan");
        agents.States.Setup(item => item.Completed(It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<string, DateTimeOffset> { ["s1"] = DateTimeOffset.UtcNow });

        MapValue session = (MapValue)((ListValue)await agents.Run("return Sessions.List()")).Items.Single();

        Assert.Equal("Plan", ((TextValue)session.Get("name")).Text);
        Assert.True(((ConditionValue)session.Get("completed")).Value);
    }

    [Fact]
    public async Task CreatingASessionReturnsItsIdentifier()
    {
        Assert.Equal("s1", ((TextValue)await agents.Run("return Sessions.Create()")).Text);
    }

    [Fact]
    public async Task SendingOpensTheSessionAndSendsTheText()
    {
        await agents.Run("Sessions.Send(\"s1\", \"hello\")");

        agents.Session.Verify(item => item.Send("hello", It.IsAny<LiveAi.PromptOptions?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RenamingAndCompletingGoThroughTheCoreStores()
    {
        await agents.Run("Sessions.Rename(\"s1\", \"New\")\nSessions.Complete(\"s1\")\nSessions.Reopen(\"s1\")");

        agents.Names.Verify(item => item.Set("s1", "New", It.IsAny<CancellationToken>()), Times.Once);
        agents.States.Verify(item => item.Complete("s1", It.IsAny<CancellationToken>()), Times.Once);
        agents.States.Verify(item => item.Reopen("s1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ANoteIsToldWithAMessage()
    {
        LiveAi.PromptOptions? told = null;
        agents.Session.Setup(item => item.Send(It.IsAny<object>(), It.IsAny<LiveAi.PromptOptions?>(), It.IsAny<CancellationToken>()))
            .Callback<object, LiveAi.PromptOptions?, CancellationToken>((_, options, _) => told = options)
            .Returns(Task.CompletedTask);

        await agents.Run("Sessions.Send(\"s1\", \"hello\", \"the screen\")");
        Assert.Equal(["the screen"], told!.Notes);

        await agents.Run("Sessions.Send(\"s1\", \"hello\")");
        Assert.Null(told);
    }

    [Fact]
    public async Task PreparingASessionAsksTheCoreForOne()
    {
        await agents.Run("Sessions.Prepare()");

        agents.Factory.Verify(item => item.Prepare(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ALargeTaskGoesOnInAnotherTurnWhileTheSessionStaysWorking()
    {
        TaskCompletionSource<object> continued = new(TaskCreationOptions.RunContinuationsAsynchronously);
        agents.Session.Setup(item => item.Send(It.IsAny<object>(), It.IsAny<LiveAi.PromptOptions?>(), It.IsAny<CancellationToken>()))
            .Callback<object, LiveAi.PromptOptions?, CancellationToken>((input, _, _) => continued.TrySetResult(input))
            .Returns(Task.CompletedTask);
        agents.Factory.SetupSequence(item => item.TakeContinuation(agents.Session.Object)).Returns(true).Returns(false);
        await agents.Run("Sessions.Open(\"s1\")");
        agents.Output.Publish(new LiveAi.PromptStateEvent { State = LiveAi.PromptSessionState.Working });

        agents.Output.Publish(new LiveAi.PromptStateEvent { State = LiveAi.PromptSessionState.Waiting });

        Assert.Equal(AutoSystem.IAgentSessionFactory.ContinuationPrompt, await continued.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.True(((ConditionValue)await agents.Run("return Sessions.IsWorking(\"s1\")")).Value);
        agents.Output.Publish(new LiveAi.PromptStateEvent { State = LiveAi.PromptSessionState.Waiting });
        Assert.False(((ConditionValue)await agents.Run("return Sessions.IsWorking(\"s1\")")).Value);
    }

    [Fact]
    public async Task InterruptingDropsWhatWouldHaveContinued()
    {
        await agents.Run("Sessions.Open(\"s1\")\nSessions.Interrupt(\"s1\")");

        agents.Factory.Verify(item => item.TakeContinuation(agents.Session.Object), Times.Once);
        agents.Session.Verify(item => item.Interrupt(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task TheHistoryLeavesOutNotesAndContinuations()
    {
        LiveAi.PromptHistoryEntry[] newestFirst =
        [
            new() { Event = new LiveAi.PromptInputEvent { Text = AutoSystem.IAgentSessionFactory.ContinuationPrompt } },
            new() { Event = new LiveAi.PromptInputEvent { Text = "open notes" } },
            new() { Event = new LiveAi.PromptInputEvent { Text = "<system-reminder>\nthe screen\n</system-reminder>" } },
        ];
        agents.Session.Setup(item => item.GetHistory(It.IsAny<CancellationToken>())).Returns(newestFirst.ToAsyncEnumerable());

        Assert.Equal("open notes", ((TextValue)await agents.Run("return Sessions.History(\"s1\").Select(item => item.text).Join(\"|\")")).Text);
    }

    [Fact]
    public async Task SessionEventsCarryTheKindOfWhatHappened()
    {
        Task<ScriptValue> running = agents.Run("constant events = Sessions.Events(\"s1\")\nreturn events.Next()");
        await agents.Run("Sessions.Open(\"s1\")");
        while (agents.Output.Subscribers == 0)
        {
            await Task.Delay(10);
        }

        agents.Output.Publish(new LiveAi.PromptDeltaEvent { Text = "hi" });

        MapValue map = Assert.IsType<MapValue>(await running.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal("delta", ((TextValue)map.Get("kind")).Text);
        Assert.Equal("hi", ((TextValue)map.Get("text")).Text);
    }

    [Fact]
    public async Task TheTourIsSeenOnceItIsMarked()
    {
        Assert.False(((ConditionValue)await agents.Run("return Tour.Seen()")).Value);

        await agents.Run("Tour.MarkSeen()");

        Assert.True(((ConditionValue)await agents.Run("return Tour.Seen()")).Value);
    }

    [Fact]
    public async Task MarkdownParsesThroughAScript()
    {
        ListValue blocks = (ListValue)await agents.Run("return Markdown.Parse(\"# Title\\n\\ntext\")");

        Assert.Equal(2, blocks.Items.Count);
        Assert.Equal("heading", ((TextValue)((MapValue)blocks.Items[0]).Get("kind")).Text);
    }

    [Fact]
    public async Task EveryFunctionNeedsTheAgentsPermission()
    {
        IInstanceContext limited = agents.Host.Context(new PermissionGrant { Permissions = new HashSet<string> { "ReadFiles" } });
        try
        {
            foreach (string call in new[] { "Sessions.List()", "Agents.List()", "Providers.List()", "Questions.Pending()", "Boot.Notice()", "Tour.Seen()" })
            {
                ScriptException exception = await Assert.ThrowsAsync<ScriptException>(async () => await agents.Run($"return {call}", limited));

                Assert.Equal("PermissionError", exception.Error.Kind.Name);
                Assert.Contains("Agents", exception.Message);
            }
        }
        finally
        {
            await limited.Stop();
        }
    }
}
