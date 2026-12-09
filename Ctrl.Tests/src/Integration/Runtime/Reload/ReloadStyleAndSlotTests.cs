namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ReloadStyleAndSlotTests
{
    private IWindowInstance Window(IInstance instance, int index = 0)
        => instance.UiRuntime!.Windows.Registry.Windows[index];

    private async Task Click(IInstance instance, string target, int window = 0)
        => await instance.Ui!.Input(Window(instance, window), new UiInputAction { Kind = UiInputKind.Click, Target = target });

    private async Task<string> Outline(IInstance instance, int window = 0)
        => await instance.Ui!.Outline(Window(instance, window));

    private async Task<SceneNode> Node(IInstance instance, string name)
    {
        await Outline(instance);
        return Window(instance).Names.Find(name).First();
    }

    [Fact]
    public async Task ComponentStateSurvivesAReloadByPositionKeyAndComponent()
    {
        await using RuntimeFixture fixture = new();
        fixture.Write("Kit.ctrl", "component Counter(label: String)\n  state hits = 0\n  Button \"{label} {hits}\" => hits += 1\n");
        string text = """
            import "Kit" as Kit

            component Frame
              Column
                slot Top
                slot

            window MainWindow
              state items = ["a", "b"]
              Column
                Kit.Counter("alone")
                for item in items key item
                  Kit.Counter(item)
                Frame
                  slot Top
                    Kit.Counter("top")
                  Kit.Counter("body")
                Text "before"
                Button "Reorder" => items.Insert(0, "new")

            """;
        string file = fixture.Write("Main.ctrl", text);
        IInstance instance = await fixture.Start(file);
        foreach (string target in new[] { "alone 0", "b 0", "b 1", "top 0", "body 0" })
        {
            await Click(instance, target);
        }

        await Click(instance, "ReorderButton");
        File.WriteAllText(file, text.Replace("\"before\"", "\"after\"", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        string outline = await Outline(instance);
        foreach (string expected in new[] { "after", "alone 1", "new 0", "a 0", "b 2", "top 1", "body 1" })
        {
            Assert.Contains($"\"{expected}\"", outline);
        }

        Assert.Contains("MainWindow.Counter.hits", report.StatesKept);
        Assert.Empty(report.Warnings);
        await instance.Stop();
    }

    [Fact]
    public async Task AComponentFromAnotherModuleDoesNotTakeTheStateOfASameNamedOne()
    {
        await using RuntimeFixture fixture = new();
        string counter = "component Counter\n  state hits = 0\n  Button \"hit {hits}\" => hits += 1\n";
        fixture.Write("One.ctrl", counter);
        fixture.Write("Two.ctrl", counter);
        string text = "import \"One\" as Kit\nimport \"Two\" as Other\n\nwindow MainWindow\n  Column\n    Kit.Counter\n";
        string file = fixture.Write("Main.ctrl", text);
        IInstance instance = await fixture.Start(file);
        await Click(instance, "hit 0");
        File.WriteAllText(file, text.Replace("    Kit.Counter", "    Other.Counter", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Contains("hit 0", await Outline(instance));
        Assert.Contains(report.Warnings, warning => warning.Contains("MainWindow.Counter.hits", StringComparison.Ordinal));
        await instance.Stop();
    }

    [Fact]
    public async Task ChangesToSlotsStyleBasesAndStyleRequestsApply()
    {
        await using RuntimeFixture fixture = new();
        fixture.Write("Theme.ctrl", "style for Text\n  BorderWidth: 4\n");
        string kit = "style Base\n  CornerRadius: 3\n\ncomponent Page\n  Column\n    slot Head\n    slot\n";
        string module = fixture.Write("Kit.ctrl", kit);
        string text = "import \"Kit\" as Kit\n\nstyle Mine extends Kit.Base\n  Opacity: 0.9\n\nwindow MainWindow\n  Kit.Page\n    slot Head\n      Text \"head\"\n    Text \"body\"\n      Style: Mine\n";
        string file = fixture.Write("Main.ctrl", text);
        IInstance instance = await fixture.Start(file);
        SceneNode body = await Node(instance, "BodyText");
        Assert.Equal(3, body.Computed.CornerRadius.TopLeft);
        Assert.Equal(0, body.Computed.BorderWidth);

        File.WriteAllText(module, kit.Replace("CornerRadius: 3", "CornerRadius: 12", StringComparison.Ordinal).Replace("    slot Head\n    slot\n", "    slot\n    slot Head\n", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        body = await Node(instance, "BodyText");
        Assert.Equal(12, body.Computed.CornerRadius.TopLeft);
        string outline = await Outline(instance);
        Assert.True(outline.IndexOf("\"body\"", StringComparison.Ordinal) < outline.IndexOf("\"head\"", StringComparison.Ordinal), outline);

        File.WriteAllText(file, "import styles from \"Theme\"\n" + text);
        report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Equal(4, (await Node(instance, "BodyText")).Computed.BorderWidth);
        await instance.Stop();
    }

    [Fact]
    public async Task ATaskAskingADialogKeepsWaitingForTheRebuiltWindow()
    {
        await using RuntimeFixture fixture = new();
        string text = """
            state answer = "none"
            state seen = ""

            window Confirm hidden
              Column
                Text "v1"
                Button "Yes" => thisWindow.Close("yes")

            function Question()
              let result = Confirm.Ask()
              answer = "{result}"

            window MainWindow
              Column
                Button "Ask" => Question()

            """;
        string file = fixture.Write("Ask.ctrl", text);
        IInstance instance = await fixture.Start(file);
        await Click(instance, "AskButton");
        File.WriteAllText(file, text.Replace("\"v1\"", "\"v2\"", StringComparison.Ordinal));
        ReloadReport report = await instance.Reload();
        Assert.True(report.Applied, report.RejectedReason);
        Assert.Equal(2, instance.WindowCount);
        int dialog = Window(instance, 0).Definition.Name == "Confirm" ? 0 : 1;
        Assert.Contains("v2", await Outline(instance, dialog));
        Assert.Equal("\"none\"", (await instance.Evaluate("answer")).Describe());
        await Click(instance, "YesButton", dialog);
        Assert.True(await instance.Ui!.WaitFor(() => instance.WindowCount == 1));
        Assert.Equal("\"yes\"", (await instance.Evaluate("answer")).Describe());
        await instance.Stop();
    }

    [Fact]
    public async Task StoppingTheInstanceEndsATaskThatIsAsking()
    {
        await using RuntimeFixture fixture = new();
        string file = fixture.Write("Stop.ctrl", "window Confirm hidden\n  Column\n    Text \"?\"\n\nwindow MainWindow\n  Column\n    Button \"Ask\" => Confirm.Ask()\n");
        IInstance instance = await fixture.Start(file);
        await Click(instance, "AskButton");
        Assert.Equal(2, instance.WindowCount);
        await instance.Stop().AsTask().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(0, instance.WindowCount);
    }
}
