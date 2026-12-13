namespace Markwardt.AutoSystem.Tests;

public sealed class QuestionPersistenceTests : IDisposable
{
    private readonly TempFolder folder = new();

    private string File => folder.File("questions.json");

    public void Dispose()
        => folder.Dispose();

    [Fact]
    public async Task QuestionsOfSessionsAreThereAgainForANewProgram()
    {
        QuestionQueue first = new(File);
        first.Retain();
        using CancellationTokenSource end = new();
        Task<string> kept = first.Ask("Which one?", "s1", end.Token);
        Task<string> own = first.Ask("Whose?", cancellation: end.Token);
        await AgentServiceFixture.Until(() => System.IO.File.Exists(File) && System.IO.File.ReadAllText(File).Contains("Whose?"));
        await end.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => kept);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => own);

        QuestionQueue second = new(File);
        await second.Load();

        // What no session can be told is asked again by whoever asked it, so it is dropped.
        PendingQuestion question = Assert.Single(second.Pending);
        Assert.Equal(("Which one?", "s1"), (question.Text, question.Session));
        Task<string> next = second.Ask("Another?");
        Assert.True(second.Pending[^1].Id > question.Id + 1);
        second.CancelAll();
    }

    [Fact]
    public async Task AnAnswerWithoutAnAskerIsPassedOnOnce()
    {
        QuestionQueue first = new(File);
        first.Retain();
        _ = first.Ask("Which one?", "s1");
        await AgentServiceFixture.Until(() => System.IO.File.Exists(File));
        QuestionQueue second = new(File);
        await second.Load();
        List<(string? Session, string Answer)> passed = [];
        second.AnsweredLater += (question, answer) => passed.Add((question.Session, answer));
        int id = Assert.Single(second.Pending).Id;

        Assert.True(await second.Answer(id, "that"));
        Assert.False(await second.Answer(id, "again"));

        Assert.Equal([("s1", "that")], passed);
        QuestionQueue third = new(File);
        await third.Load();
        Assert.Empty(third.Pending);
    }

    [Fact]
    public async Task WithdrawingASessionsQuestionsRemovesThem()
    {
        QuestionQueue first = new(File);
        first.Retain();
        _ = first.Ask("Which one?", "s1");
        await AgentServiceFixture.Until(() => System.IO.File.Exists(File));
        QuestionQueue second = new(File);
        await second.Load();

        await second.Withdraw("s1");

        Assert.Empty(second.Pending);
    }
}
