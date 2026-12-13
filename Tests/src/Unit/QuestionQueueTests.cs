namespace Markwardt.AutoSystem.Tests;

public sealed class QuestionQueueTests
{
    [Fact]
    public async Task AnsweringCompletesTheQuestion()
    {
        QuestionQueue queue = new();
        int changes = 0;
        queue.Changed += () => changes++;
        Task<string> ask = queue.Ask("Which layout?");
        PendingQuestion question = Assert.Single(queue.Pending);
        Assert.Equal("Which layout?", question.Text);
        Assert.True(await queue.Answer(question.Id, "us"));
        Assert.Equal("us", await ask);
        Assert.Empty(queue.Pending);
        Assert.True(changes >= 2);
    }

    [Fact]
    public async Task QuestionsStayInOrder()
    {
        QuestionQueue queue = new();
        Task<string> first = queue.Ask("one");
        Task<string> second = queue.Ask("two");
        Assert.Equal(["one", "two"], queue.Pending.Select(p => p.Text));
        await queue.Answer(queue.Pending[0].Id, "1");
        Assert.Equal("1", await first);
        Assert.Equal("two", Assert.Single(queue.Pending).Text);
        await queue.Answer(queue.Pending[0].Id, "2");
        Assert.Equal("2", await second);
    }

    [Fact]
    public async Task CancellingWithdrawsTheQuestion()
    {
        QuestionQueue queue = new();
        using CancellationTokenSource source = new();
        Task<string> ask = queue.Ask("x", cancellation: source.Token);
        await source.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ask);
        Assert.Empty(queue.Pending);
    }

    [Fact]
    public async Task CancelAllWithdrawsEverything()
    {
        QuestionQueue queue = new();
        Task<string> a = queue.Ask("a");
        Task<string> b = queue.Ask("b");
        queue.CancelAll();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => a);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => b);
    }

    [Fact]
    public async Task AnsweringAnUnknownQuestionFails()
        => Assert.False(await new QuestionQueue().Answer(42, "x"));
}
