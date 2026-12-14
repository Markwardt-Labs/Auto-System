namespace Markwardt.AutoSystem.Tests;

/// <summary>What the service adds to a request: other work going on, attached files, and another try when one failed.</summary>
public sealed class AgentServiceHelpTests : IAsyncDisposable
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

    [Fact]
    public async Task AnAgentIsToldWhatOtherSessionsAreDoing()
    {
        AgentService service = await fixture.Build();
        string busy = await service.Create();
        await service.Rename(busy, "Install krita");
        fixture.Session(busy).Hang();
        await service.Send(busy, "install krita");
        await AgentServiceFixture.Until(() => fixture.Session(busy).Prompts.Count == 1);

        string other = await service.Create();
        await service.Send(other, "open notes", "the screen");
        await AgentServiceFixture.Until(() => fixture.Session(other).Prompts.Count == 1);

        string notes = string.Join('\n', fixture.Session(other).Prompts[0].Notes);
        Assert.Contains("the screen", notes);
        Assert.Contains("Install krita", notes);
    }

    [Fact]
    public async Task PicturesAreAttachedOtherFilesAreNamedAndMissingOnesRefused()
    {
        AgentService service = await fixture.Build();
        string id = await service.Create();
        string picture = fixture.Folder.File("shot.png");
        string archive = fixture.Folder.File("data.bin");
        PngWriter.Solid(picture, 2, 2, 1, 2, 3);
        await File.WriteAllTextAsync(archive, "x");

        await service.Send(id, "look", attachments: [picture, archive]);
        await AgentServiceFixture.Until(() => fixture.Session(id).Prompts.Count == 1);

        FakePrompt prompt = fixture.Session(id).Prompts[0];
        Assert.Equal("shot.png", Assert.Single(prompt.Attachments).Name);
        Assert.Contains(archive, string.Join('\n', prompt.Notes));
        await Assert.ThrowsAsync<AgentServiceException>(() => service.Send(id, "look", attachments: [fixture.Folder.File("none.png")]));
    }

    [Fact]
    public async Task AFailedAnswerSaysWhyAndTheMessageCanBeGivenToAnAgentAgain()
    {
        AgentService service = await fixture.Build();
        ConcurrentQueue<AgentEvent> events = Watch(service);
        string id = await service.Create();
        fixture.Session(id).Fail("429 rate limit exceeded");
        await service.Send(id, "open notes");
        await AgentServiceFixture.Until(() => events.Any(entry => entry.Kind == "failure"));
        Assert.Equal("limit", events.First(entry => entry.Kind == "failure").Reason);
        await AgentServiceFixture.Until(() => !service.IsWorking(id));

        Assert.Equal(id, await service.Retry(id, "main"));
        await AgentServiceFixture.Until(() => fixture.Session(id).Prompts.Count == 2);
        Assert.Equal("open notes", fixture.Session(id).Prompts[1].Text);
        await Assert.ThrowsAsync<AgentServiceException>(() => service.Retry(id, "nobody"));
    }
}
