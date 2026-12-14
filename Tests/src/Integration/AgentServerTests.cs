namespace Markwardt.AutoSystem.Tests;

/// <summary>The service and its clients over a real socket.</summary>
public sealed class AgentServerTests : IAsyncLifetime
{
    private readonly AgentServiceFixture fixture = new();
    private readonly List<RemoteAgentService> clients = [];
    private readonly ConcurrentQueue<string> notified = new();
    private AgentService service = null!;
    private AgentServer server = null!;

    private string Socket => fixture.Folder.File("run/agent.sock");

    public async Task InitializeAsync()
    {
        service = await fixture.Build();
        server = Serve(service);
    }

    public async Task DisposeAsync()
    {
        foreach (RemoteAgentService client in clients)
        {
            await client.DisposeAsync();
        }

        await server.DisposeAsync();
        await fixture.DisposeAsync();
    }

    private AgentServer Serve(AgentService target)
    {
        AgentServer created = new(target, fixture.Questions, Socket);
        created.Unattended += (title, _) => notified.Enqueue(title);
        created.Listen();
        return created;
    }

    private RemoteAgentService Connect(bool isInterface = false)
    {
        RemoteAgentService client = new(Socket, isInterface);
        clients.Add(client);
        return client;
    }

    [Fact]
    public async Task ASessionIsWorkedWithFromAnotherProgram()
    {
        RemoteAgentService client = Connect();
        ConcurrentQueue<AgentEvent> events = new();
        ConcurrentQueue<string> changed = new();
        client.Activity += events.Enqueue;
        client.SessionChanged += changed.Enqueue;

        string id = await client.Create();
        await client.Rename(id, "Notes");
        await client.Send(id, "open notes");

        await AgentServiceFixture.Until(() => events.Any(entry => entry is { Kind: "state", Working: false }));
        Assert.Contains(events, entry => entry.Kind == "message" && entry.Text == "done: open notes" && entry.Session == id);
        SessionSummary listed = Assert.Single(await client.List());
        Assert.Equal((id, "Notes", false), (listed.Id, listed.Name, listed.Working));
        Assert.Equal(["input", "message"], (await client.Conversation(id, 10)).Select(entry => entry.Kind));
        Assert.Equal("main", (await client.Open(id))!.Id);
        Assert.Equal("main", (await client.GetAgent(id))!.Id);
        await client.Complete(id);
        Assert.Equal([id], await client.Expired(TimeSpan.Zero));
        await client.Reopen(id);
        await client.Close(id);
        await client.Delete(id);
        Assert.Empty(await client.List());
        Assert.Contains(id, changed);
    }

    [Fact]
    public async Task WhatTheServiceRefusesArrivesAsItsError()
    {
        RemoteAgentService client = Connect();

        AgentServiceException missing = await Assert.ThrowsAsync<AgentServiceException>(() => client.Interrupt("nothing"));
        AgentServiceException unknown = await Assert.ThrowsAsync<AgentServiceException>(() => client.Create("nobody"));

        Assert.True(missing.NotFound);
        Assert.Contains("nobody", unknown.Message);
        Assert.False(await client.Answer(99, "x"));
    }

    [Fact]
    public async Task AQuestionOfOneProgramIsAnsweredByAnother()
    {
        RemoteAgentService asking = Connect();
        RemoteAgentService answering = Connect();
        ConcurrentQueue<IReadOnlyList<PendingQuestion>> seen = new();
        answering.QuestionsChanged += seen.Enqueue;
        await answering.Questions();

        Task<string> answer = asking.Ask("Which layout?");
        await AgentServiceFixture.Until(() => seen.Any(pending => pending.Count == 1));
        PendingQuestion question = Assert.Single(await answering.Questions());
        Assert.True(await answering.Answer(question.Id, "us"));

        Assert.Equal("us", await answer);
    }

    [Fact]
    public async Task AWithdrawnQuestionIsGone()
    {
        RemoteAgentService client = Connect();
        using CancellationTokenSource withdraw = new();
        Task<string> answer = client.Ask("Still there?", cancellation: withdraw.Token);
        await AgentServiceFixture.Until(async () => (await client.Questions()).Count == 1);

        await withdraw.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => answer);
        await AgentServiceFixture.Until(async () => (await client.Questions()).Count == 0);
    }

    [Fact]
    public async Task ARestartOfTheServiceKeepsClientsGoing()
    {
        RemoteAgentService watching = Connect();
        RemoteAgentService asking = Connect();
        ConcurrentQueue<AgentEvent> events = new();
        watching.Activity += events.Enqueue;
        await watching.List();
        Task<string> answer = asking.Ask("Which disk?");
        await AgentServiceFixture.Until(async () => (await watching.Questions()).Count == 1);

        await service.DisposeAsync();
        await server.DisposeAsync();
        service = await fixture.Build();
        await service.Start();
        server = Serve(service);

        await AgentServiceFixture.Until(() => events.Any(entry => entry.Kind == "reconnected"));
        await AgentServiceFixture.Until(async () => (await watching.Questions()).Count == 1);
        Assert.True(await watching.Answer((await watching.Questions())[0].Id, "the first"));
        Assert.Equal("the first", await answer);
    }

    [Fact]
    public async Task TheUserIsNotifiedOnlyWithoutAUserInterface()
    {
        RemoteAgentService plain = Connect();
        string id = await plain.Create();
        await plain.Send(id, "work");
        await AgentServiceFixture.Until(() => notified.Contains("The agent finished"));
        notified.Clear();

        RemoteAgentService shell = Connect(isInterface: true);
        ConcurrentQueue<AgentEvent> events = new();
        shell.Activity += events.Enqueue;
        await shell.List();
        await shell.Send(id, "more work");
        await AgentServiceFixture.Until(() => events.Any(entry => entry is { Kind: "state", Working: false }));

        Assert.Empty(notified);
    }

    [Fact]
    public async Task OnlyOneServiceHasTheSocketAndOnlyItsOwnerGetsToIt()
    {
        await using AgentServer second = new(service, fixture.Questions, Socket);

        Assert.Throws<InvalidOperationException>(second.Listen);
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Socket));
    }

    [Fact]
    public async Task WithoutAServiceACallFails()
    {
        await using RemoteAgentService client = new(fixture.Folder.File("nothing.sock"), patience: TimeSpan.FromMilliseconds(200));

        AgentServiceException failure = await Assert.ThrowsAsync<AgentServiceException>(() => client.List());

        Assert.True(failure.Disconnected);
    }
}
