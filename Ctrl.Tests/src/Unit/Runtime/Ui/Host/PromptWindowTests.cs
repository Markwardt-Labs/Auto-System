namespace Markwardt.ControlScript.Tests;

public sealed class PromptWindowTests : IDisposable
{
    private readonly OffscreenPlatform platform = new();

    public void Dispose()
        => platform.Dispose();

    private PromptWindow Create(string text)
    {
        PromptWindow prompt = new(platform, new IWindowController.Factory(new GuiServices(measurer: new FakeTextMeasurer())), new PromptOptions { Text = text });
        prompt.Controller.Render();
        return prompt;
    }

    private IEnumerable<SceneNode> Nodes(SceneNode node)
        => node.Children.SelectMany(Nodes).Prepend(node);

    private void AssertInView(PromptWindow prompt, string name)
    {
        SceneNode node = Nodes(prompt.Controller.Root).Single(candidate => candidate.Name == name);
        Assert.True(node.Bounds.Height > 0, name);
        Assert.InRange(node.Bounds.Y + node.Bounds.Height, 0, prompt.Controller.Window.Height);
        Assert.InRange(node.Bounds.X + node.Bounds.Width, 0, prompt.Controller.Window.Width);
    }

    [Fact]
    public void AShortQuestionGetsASmallWindow()
    {
        PromptWindow prompt = Create("Your name?");

        Assert.Equal((360, 160), (prompt.Controller.Window.Width, prompt.Controller.Window.Height));
        AssertInView(prompt, "PromptInput");
        AssertInView(prompt, "OkayButton");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(200)]
    public void ALongQuestionKeepsTheInputAndTheButtonsInView(int lines)
    {
        PromptWindow prompt = Create(string.Join('\n', Enumerable.Range(0, lines).Select(line => $"trusted 4c1efbaaf640 /usr/share/auto-system/System/Lib/Module{line}.ctrl")));

        Assert.Equal(720, prompt.Controller.Window.Width);
        Assert.InRange(prompt.Controller.Window.Height, 200, 640);
        AssertInView(prompt, "PromptInput");
        AssertInView(prompt, "OkayButton");
        AssertInView(prompt, "CancelButton");
    }
}
