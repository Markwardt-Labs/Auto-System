namespace Markwardt.AutoSystem.Tests;

public sealed class AgentServiceTests : IAsyncDisposable
{
    private readonly AgentServiceFixture fixture = new();

    public ValueTask DisposeAsync()
        => fixture.DisposeAsync();

    private static ConcurrentQueue<AgentEvent> Watch(IAgentService service)
    {
        ConcurrentQueue<AgentEvent> events = new();
        service.Activity += events.Enqueue;
        return events;
    }

    private static bool Ended(ConcurrentQueue<AgentEvent> events)
        => events.Any(entry => entry is { Kind: "state", Working: false });

    [Fact]
    public async Task ASentMessageIsWorkedOnAndTheWorkIsForgottenWhenDone()
    {
        AgentService service = await fixture.Build();
        ConcurrentQueue<AgentEvent> events = Watch(service);
        string id = await service.Create();

        await service.Send(id, "open notes");

        await AgentServiceFixture.Until(() => Ended(events));
        Assert.Equal("open notes", Assert.Single(events, entry => entry.Kind == "input").Text);
        Assert.Contains(events, entry => entry.Kind == "message" && entry.Text == "done: open notes");
        Assert.False(service.IsWorking(id));
        await AgentServiceFixture.Until(async () => (await fixture.Turns.All()).Count == 0);
        Assert.Equal(id, Assert.Single(await service.List()).Id);
    }

    [Fact]
    public async Task WorkThatARestartCutOffIsTakenUpAgain()
    {
        AgentService first = await fixture.Build();
        string id = await first.Create();
        fixture.Session(id).Hang();
        await first.Send(id, "a long job");
        await AgentServiceFixture.Until(() => fixture.Session(id).Prompts.Count == 1);
        await AgentServiceFixture.Until(async () => (await fixture.Turns.All()).ContainsKey(id));

        await first.DisposeAsync();
        Assert.Contains(id, (await fixture.Turns.All()).Keys);

        AgentService second = await fixture.Build();
        ConcurrentQueue<AgentEvent> events = Watch(second);
        await second.Start();

        await AgentServiceFixture.Until(() => Ended(events));
        Assert.Contains(events, entry => entry.Kind == "resumed" && entry.Session == id);
        Assert.Equal(IAgentService.ResumePrompt, fixture.Session(id).Prompts[^1].Text);
        Assert.DoesNotContain(events, entry => entry.Kind == "input" && entry.Text == IAgentService.ResumePrompt);
        await AgentServiceFixture.Until(async () => (await fixture.Turns.All()).Count == 0);
    }

    [Fact]
    public async Task WorkThatWasCutOffTooOftenIsGivenUp()
    {
        AgentService first = await fixture.Build();
        string id = await first.Create();
        await first.DisposeAsync();
        await fixture.Turns.Record(id, 3);

        AgentService second = await fixture.Build();
        ConcurrentQueue<AgentEvent> events = Watch(second);
        await second.Start();

        Assert.Equal("failure", Assert.Single(events).Kind);
        Assert.Empty(fixture.Session(id).Prompts);
        Assert.Empty(await fixture.Turns.All());
    }

    [Fact]
    public async Task AQuestionOutlivesARestartAndItsAnswerGoesToTheSession()
    {
        AgentService first = await fixture.Build();
        string id = await first.Create();
        fixture.Session(id).Hang();
        await first.Send(id, "set up the printer");
        await AgentServiceFixture.Until(() => fixture.Session(id).Prompts.Count == 1);
        _ = fixture.Session(id).Configuration.Asker!("Which printer?", CancellationToken.None);
        await AgentServiceFixture.Until(async () => (await first.Questions()).Count == 1);
        await first.DisposeAsync();

        AgentService second = await fixture.Build();
        ConcurrentQueue<AgentEvent> events = Watch(second);
        await second.Start();

        // The session waits for the answer and is not taken up before it.
        Assert.DoesNotContain(events, entry => entry.Kind == "resumed");
        PendingQuestion question = Assert.Single(await second.Questions());
        Assert.Equal("Which printer?", question.Text);
        Assert.Equal(id, question.Session);
        Assert.True(await second.Answer(question.Id, "the laser one"));

        await AgentServiceFixture.Until(() => fixture.Session(id).Prompts.Any(prompt => prompt.Text == "the laser one"));
        Assert.Contains("Which printer?", Assert.Single(fixture.Session(id).Prompts.Last().Notes));
        Assert.Empty(await second.Questions());
    }

    [Fact]
    public async Task InterruptedWorkIsNotTakenUpAgain()
    {
        AgentService service = await fixture.Build();
        string id = await service.Create();
        fixture.Session(id).Hang();
        await service.Send(id, "a long job");
        await AgentServiceFixture.Until(async () => (await fixture.Turns.All()).Count == 1);

        await service.Interrupt(id);

        await AgentServiceFixture.Until(async () => (await fixture.Turns.All()).Count == 0);
    }

    [Fact]
    public async Task ADeletedSessionLosesItsNameAndIsAnnounced()
    {
        AgentService service = await fixture.Build();
        ConcurrentQueue<string> changed = new();
        service.SessionChanged += changed.Enqueue;
        string id = await service.Create();
        await service.Rename(id, "Printer");
        Assert.Equal("Printer", Assert.Single(await service.List()).Name);

        await service.Delete(id);

        Assert.Empty(await service.List());
        Assert.Null(await fixture.Names.Get(id));
        Assert.Equal([id, id, id], changed);
    }

    [Fact]
    public async Task CompletionIsListedAndSendingReopens()
    {
        AgentService service = await fixture.Build();
        string id = await service.Create();

        await service.Complete(id);
        Assert.NotNull(Assert.Single(await service.List()).CompletedAt);
        await service.Send(id, "one more thing");

        Assert.Null(Assert.Single(await service.List()).CompletedAt);
    }

    [Fact]
    public async Task WhatDoesNotExistIsNotFound()
    {
        AgentService service = await fixture.Build();

        Assert.True((await Assert.ThrowsAsync<AgentServiceException>(() => service.Create("nobody"))).NotFound);
        Assert.True((await Assert.ThrowsAsync<AgentServiceException>(() => service.Interrupt("nothing"))).NotFound);
    }

    [Fact]
    public async Task TheConversationIsNotCrowdedOutByTheToolsUsed()
    {
        AgentService service = await fixture.Build();
        ConcurrentQueue<AgentEvent> events = Watch(service);
        string id = await service.Create();
        fixture.Session(id).ReplyWith(prompt =>
        [
            new PromptMessageEvent { Text = "done" },
            .. Enumerable.Range(0, 5).Select(number => new PromptToolCallEvent { Id = $"{number}", Name = "shell", Input = "{}" }),
        ]);
        await service.Send(id, "open notes");
        await AgentServiceFixture.Until(() => Ended(events));

        Assert.Contains(await service.Conversation(id, 2), entry => entry.Kind == "message");
        Assert.All(await service.History(id, 2), entry => Assert.Equal("toolCall", entry.Kind));
        Assert.Equal(2, (await service.History(id, 2)).Count);
    }
}
