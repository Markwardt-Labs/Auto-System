namespace Markwardt.ControlScript.Tests;

public sealed class CanvasRecorderTextTests
{
    [Fact]
    public void DrawTextRecordsFontFamiliesAndStyle()
    {
        CanvasRecorder recorder = new(100, 50);

        recorder.DrawText(1, 2, "hi", new SceneColor(255, 255, 255), 16, ["Mono", "monospace"], true, true);

        CanvasCommand command = Assert.Single(recorder.Commands);
        Assert.Equal(CanvasCommandKind.DrawText, command.Kind);
        Assert.Equal(["Mono", "monospace"], command.Families);
        Assert.True(command.Bold);
        Assert.True(command.Italic);
        Assert.Equal(16, command.FontSize);
    }

    [Fact]
    public void DrawTextDefaultsToTheThemeFontWithoutStyle()
    {
        CanvasRecorder recorder = new(100, 50);

        recorder.DrawText(0, 0, "hi", new SceneColor(0, 0, 0));

        CanvasCommand command = Assert.Single(recorder.Commands);
        Assert.Null(command.Families);
        Assert.False(command.Bold);
        Assert.False(command.Italic);
    }
}
