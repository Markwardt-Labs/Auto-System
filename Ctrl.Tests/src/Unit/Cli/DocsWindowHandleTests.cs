namespace Markwardt.ControlScript.Tests;

public sealed class DocsWindowHandleTests
{
    private readonly DocsGenerator docs = new(new IBuiltinRegistry.Factory().Create(), new WidgetCatalog());

    [Theory]
    [InlineData("Window.Close(result = null)")]
    [InlineData("Window.Wait()")]
    [InlineData("WindowName.Ask(...arguments)")]
    [InlineData("WindowName.Open(...arguments)")]
    [InlineData("Window.IsOpen")]
    public void TheWindowTopicDescribesTheHandle(string signature)
        => Assert.Contains(docs.Topic("window"), entry => entry.Signature == signature);

    [Fact]
    public void TheOverviewListsTheWindowTypeAndSearchFindsItsMembers()
    {
        Assert.Single(docs.Overview(), entry => entry.Kind == "type" && entry.Name == "Window");
        Assert.Contains(docs.Search("hidden window"), entry => entry.Signature == "WindowName.Ask(...arguments)");
    }
}
