namespace Markwardt.ControlScript.Tests;

public sealed class QueryRendererTests
{
    private readonly QueryRenderer renderer = new(new TextEdits());

    private RenameResult Rename(bool dryRun)
    {
        string before = "function Add()\n  1\n\nfunction Main()\n  Add()\n";
        string after = "function Sum()\n  1\n\nfunction Main()\n  Sum()\n";
        TextEdit First()
            => new() { Span = Span(1, 10, 3, 9), NewText = "Sum" };
        TextEdit Second()
            => new() { Span = Span(5, 3, 3, 38), NewText = "Sum" };
        return new()
        {
            Success = true,
            DryRun = dryRun,
            Files = new Dictionary<string, string> { ["/a.ctrl"] = after },
            Originals = new Dictionary<string, string> { ["/a.ctrl"] = before },
            Edits = new Dictionary<string, IReadOnlyList<TextEdit>> { ["/a.ctrl"] = [First(), Second()] },
            Occurrences = 2,
        };
    }

    private SourceSpan Span(int line, int column, int length, int offset)
        => new() { File = "/a.ctrl", Start = new SourceLocation { Line = line, Column = column, Offset = offset }, End = new SourceLocation { Line = line, Column = column + length, Offset = offset + length } };

    [Theory]
    [InlineData("Human")]
    [InlineData("Compact")]
    public void ADryRunPrintsTheUnifiedDiffAndSaysWhatWouldChange(string formatName)
    {
        string text = renderer.Render(Rename(true), Enum.Parse<OutputFormat>(formatName));

        Assert.StartsWith("--- /a.ctrl\n+++ /a.ctrl\n@@ -1,6 +1,6 @@\n", text);
        Assert.Contains("-function Add()\n+function Sum()", text);
        Assert.Contains("-  Add()\n+  Sum()", text);
        Assert.Contains("would rename 2 places in 1 file", text);
        Assert.DoesNotContain("renamed", text);
    }

    [Fact]
    public void ACompactRealRenamePrintsOnlyTheSummary()
        => Assert.Equal("renamed 2 places in 1 file: /a.ctrl", renderer.Render(Rename(false), OutputFormat.Compact));

    [Fact]
    public void ADryRunInJsonListsTheDiffAndEveryEdit()
    {
        JsonNode json = JsonNode.Parse(renderer.Render(Rename(true), OutputFormat.Json))!;

        Assert.True(json["dryRun"]!.GetValue<bool>());
        JsonNode file = json["files"]![0]!;
        Assert.Contains("+function Sum()", file["diff"]!.GetValue<string>());
        JsonArray edits = file["edits"]!.AsArray();
        Assert.Equal(2, edits.Count);
        Assert.Equal("Add", edits[0]!["oldText"]!.GetValue<string>());
        Assert.Equal("Sum", edits[0]!["newText"]!.GetValue<string>());
        Assert.Equal(1, edits[0]!["line"]!.GetValue<int>());
        Assert.Equal(10, edits[0]!["column"]!.GetValue<int>());
        Assert.Equal(13, edits[0]!["endColumn"]!.GetValue<int>());
    }
}
