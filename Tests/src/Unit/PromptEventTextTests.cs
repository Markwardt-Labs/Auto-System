namespace Markwardt.AutoSystem.Tests;

public sealed class PromptEventTextTests
{
    [Fact]
    public void AShellCallShowsItsCommandAndOtherToolsTheirInput()
    {
        Assert.Equal("$ apt-get update", PromptEventText.Describe(new PromptToolCallEvent { Id = "1", Name = "shell", Input = """{"command":"apt-get update"}""" }));
        Assert.Equal("""launch_app {"command":"steam"}""", PromptEventText.Describe(new PromptToolCallEvent { Id = "2", Name = "launch_app", Input = """{"command":"steam"}""" }));
    }

    [Fact]
    public void OnlyCommandsAndMessagesGetALineAndLongTextIsCut()
    {
        Assert.Equal("$ ls", PromptEventText.Summarize(new PromptToolCallEvent { Id = "1", Name = "shell", Input = """{"command":"ls"}""" }));
        Assert.Equal("one two", PromptEventText.Summarize(new PromptMessageEvent { Text = "one\ntwo\n" }));
        Assert.Null(PromptEventText.Summarize(new PromptMessageEvent { Text = "   " }));
        Assert.Null(PromptEventText.Summarize(new PromptMessageEvent { Text = """{"succeeded":true}""" }));
        Assert.Null(PromptEventText.Summarize(new PromptToolCallEvent { Id = "3", Name = "StructuredOutput", Input = """{"succeeded":true}""" }));
        string cut = PromptEventText.Summarize(new PromptMessageEvent { Text = new string('x', 500) })!;
        Assert.Equal(183, cut.Length);
        Assert.EndsWith("...", cut, StringComparison.Ordinal);
    }
}
