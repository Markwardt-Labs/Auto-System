namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class LocalCommandTests : IDisposable
{
    private readonly CommandFixture fixture = new();
    private readonly TemporaryFolder folder = new();

    public void Dispose()
        => folder.Dispose();

    private Diagnostic Diag(string code, bool error = true)
        => new() { Code = code, Message = "m", Severity = error ? DiagnosticSeverity.Error : DiagnosticSeverity.Warning, Span = new SourceText("/work/a.ctrl", "abc\n").GetSpan(0, 3) };

    private void ReportReturns(params Diagnostic[] diagnostics)
        => fixture.Checker.Setup(item => item.Check(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>())).Returns<string, string?, CancellationToken>((path, _, _) => ValueTask.FromResult(new DiagnosticReport { File = path, Diagnostics = diagnostics }));

    [Fact]
    public async Task CheckCleanFilePrintsOkAndExitsZero()
    {
        ReportReturns();

        CliResult result = await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Equal("ok\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task CheckWithErrorsExitsOneAndRendersInTheChosenFormat()
    {
        ReportReturns(Diag("E0204"));
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Human)).Returns("rendered human");

        CliResult result = await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Human, "a.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("rendered human", result.Output);
    }

    [Fact]
    public async Task CheckWithWarningsOnlyExitsZero()
    {
        ReportReturns(Diag("W0101", false));
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Compact)).Returns("a.ctrl:1:1 W0101 m");

        CliResult result = await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Contains("W0101", result.Output);
    }

    [Fact]
    public async Task CheckJsonPrintsTheRendererJson()
    {
        ReportReturns();
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Json)).Returns("""{"ok":true}""");

        CliResult result = await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Json, "a.ctrl");

        Assert.Equal("""{"ok":true}""" + "\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task CheckOfSeveralFilesPrintsAJsonArray()
    {
        ReportReturns();
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Json)).Returns("""{"ok":true}""");

        CliResult result = await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Json, "a.ctrl", "b.ctrl");

        Assert.Equal(2, JsonNode.Parse(result.Output)!.AsArray().Count);
    }

    [Fact]
    public async Task CheckResolvesPathsAgainstTheWorkingDirectory()
    {
        ReportReturns();

        await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Compact, "sub/a.ctrl", "/abs/b.ctrl");

        fixture.Checker.Verify(item => item.Check("/work/sub/a.ctrl", "/work", It.IsAny<CancellationToken>()), Times.Once);
        fixture.Checker.Verify(item => item.Check("/abs/b.ctrl", "/work", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckWithoutFilesIsAUsageError()
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new CheckCommand(fixture.Services.Object), OutputFormat.Compact));

    [Fact]
    public async Task FixWritesTheFixedText()
    {
        string file = folder.Write("a.ctrl", "old");
        fixture.Fixer.Setup(item => item.Fix(file, "old", It.IsAny<CancellationToken>())).ReturnsAsync(new FixResult { Text = "new", Changed = true, Applied = [new AppliedFix { Code = "E0204", Description = "rename to 'Color'", Span = Diag("E0204").Span }], Remaining = [] });
        fixture.Edits.Setup(item => item.Diff(file, "old", "new")).Returns("--- diff");

        CliResult result = await fixture.Invoke(new FixCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Equal(0, result.Exit);
        Assert.Contains("fixed E0204 1:1 rename to 'Color'", result.Output);
        fixture.Committer.Verify(item => item.Commit(It.Is<IReadOnlyDictionary<string, string>>(files => files[file] == "new"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FixDryRunPrintsTheDiffAndWritesNothing()
    {
        string file = folder.Write("a.ctrl", "old");
        fixture.Fixer.Setup(item => item.Fix(file, "old", It.IsAny<CancellationToken>())).ReturnsAsync(new FixResult { Text = "new", Changed = true, Applied = [], Remaining = [] });
        fixture.Edits.Setup(item => item.Diff(file, "old", "new")).Returns("--- a\n+++ b");

        CliResult result = await fixture.Invoke(new FixCommand(fixture.Services.Object), OutputFormat.Human, file, "--dry-run");

        Assert.Contains("--- a", result.Output);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FixWithNothingToFixPrintsOk()
    {
        string file = folder.Write("a.ctrl", "same");
        fixture.Fixer.Setup(item => item.Fix(file, "same", It.IsAny<CancellationToken>())).ReturnsAsync(new FixResult { Text = "same", Changed = false, Applied = [], Remaining = [] });

        CliResult result = await fixture.Invoke(new FixCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Equal("ok\n", result.Output.Replace("\r\n", "\n"));
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FixWithRemainingErrorsExitsOne()
    {
        string file = folder.Write("a.ctrl", "x");
        fixture.Fixer.Setup(item => item.Fix(file, "x", It.IsAny<CancellationToken>())).ReturnsAsync(new FixResult { Text = "x", Changed = false, Applied = [], Remaining = [Diag("E0100")] });
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Compact)).Returns("remaining");

        CliResult result = await fixture.Invoke(new FixCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Equal(1, result.Exit);
        Assert.Contains("remaining", result.Output);
    }

    [Fact]
    public async Task FixOfAMissingFileFails()
    {
        CliResult result = await fixture.Invoke(new FixCommand(fixture.Services.Object), OutputFormat.Compact, folder.Combine("missing.ctrl"));

        Assert.Equal(1, result.Exit);
        Assert.Contains("cannot read", result.Error);
    }

    [Fact]
    public async Task FixJsonIncludesAppliedAndRemaining()
    {
        string file = folder.Write("a.ctrl", "old");
        fixture.Fixer.Setup(item => item.Fix(file, "old", It.IsAny<CancellationToken>())).ReturnsAsync(new FixResult { Text = "new", Changed = true, Applied = [new AppliedFix { Code = "E1", Description = "d", Span = Diag("E1").Span }], Remaining = [] });
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Json)).Returns("""{"ok":true,"diagnostics":[]}""");

        CliResult result = await fixture.Invoke(new FixCommand(fixture.Services.Object), OutputFormat.Json, file);

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.True(json["changed"]!.GetValue<bool>());
        Assert.Equal("E1", json["applied"]![0]!["code"]!.GetValue<string>());
        Assert.True(json["remaining"]!["ok"]!.GetValue<bool>());
    }

    [Fact]
    public async Task FmtWritesChangedFiles()
    {
        string file = folder.Write("a.ctrl", "x  =  1");
        fixture.Formatter.Setup(item => item.Format(file, "x  =  1")).Returns(new FormatResult { Text = "x = 1", Changed = true, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Equal(0, result.Exit);
        Assert.Contains($"formatted {file}", result.Output);
        fixture.Committer.Verify(item => item.Commit(It.Is<IReadOnlyDictionary<string, string>>(files => files[file] == "x = 1"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task FmtOfACanonicalFilePrintsOkAndWritesNothing()
    {
        string file = folder.Write("a.ctrl", "x = 1");
        fixture.Formatter.Setup(item => item.Format(file, "x = 1")).Returns(new FormatResult { Text = "x = 1", Changed = false, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Equal("ok\n", result.Output.Replace("\r\n", "\n"));
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FmtCheckReportsAndExitsOneWithoutWriting()
    {
        string file = folder.Write("a.ctrl", "x  = 1");
        fixture.Formatter.Setup(item => item.Format(file, "x  = 1")).Returns(new FormatResult { Text = "x = 1", Changed = true, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Human, file, "--check");

        Assert.Equal(1, result.Exit);
        Assert.Contains("would be reformatted", result.Output);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FmtCheckCompactListsPathsOnly()
    {
        string file = folder.Write("a.ctrl", "x  = 1");
        fixture.Formatter.Setup(item => item.Format(file, "x  = 1")).Returns(new FormatResult { Text = "x = 1", Changed = true, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, file, "--check");

        Assert.Equal(file + "\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task FmtCheckOfACanonicalFileExitsZero()
    {
        string file = folder.Write("a.ctrl", "x = 1");
        fixture.Formatter.Setup(item => item.Format(file, "x = 1")).Returns(new FormatResult { Text = "x = 1", Changed = false, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, file, "--check");

        Assert.Equal(0, result.Exit);
    }

    [Fact]
    public async Task FmtStdoutPrintsTheResultWithoutWriting()
    {
        string file = folder.Write("a.ctrl", "x  = 1");
        fixture.Formatter.Setup(item => item.Format(file, "x  = 1")).Returns(new FormatResult { Text = "x = 1\n", Changed = true, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, file, "--stdout");

        Assert.Equal("x = 1\n", result.Output);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FmtStdoutWithSeveralFilesIsAUsageError()
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "b.ctrl", "--stdout"));

    [Fact]
    public async Task FmtOfAFileWithSyntaxErrorsExitsOneAndLeavesItAlone()
    {
        string file = folder.Write("a.ctrl", "if (");
        fixture.Formatter.Setup(item => item.Format(file, "if (")).Returns(new FormatResult { Text = "if (", Changed = false, Succeeded = false, Diagnostics = [Diag("E0100")] });
        fixture.Diagnostics.Setup(item => item.Render(It.IsAny<DiagnosticReport>(), OutputFormat.Compact)).Returns("a.ctrl:1:1 E0100 m");

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, file);

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0100", result.Error);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task FmtOfAMissingFileFails()
    {
        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Compact, folder.Combine("missing.ctrl"));

        Assert.Equal(1, result.Exit);
        Assert.Contains("cannot read", result.Error);
        Assert.DoesNotContain("ok", result.Output);
    }

    [Fact]
    public async Task FmtJsonListsFiles()
    {
        string file = folder.Write("a.ctrl", "x = 1");
        fixture.Formatter.Setup(item => item.Format(file, "x = 1")).Returns(new FormatResult { Text = "x = 1", Changed = false, Succeeded = true, Diagnostics = [] });

        CliResult result = await fixture.Invoke(new FmtCommand(fixture.Services.Object), OutputFormat.Json, file);

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.True(json["ok"]!.GetValue<bool>());
        Assert.False(json["files"]![0]!["changed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task OutlineRendersAndExitsByDiagnostics()
    {
        OutlineResult outline = new() { File = "/work/a.ctrl", Imports = [], Entries = [] };
        fixture.Outliner.Setup(item => item.Outline("/work/a.ctrl", null, It.IsAny<CancellationToken>())).ReturnsAsync(outline);
        fixture.Queries.Setup(item => item.Render(outline, OutputFormat.Compact)).Returns("function Main() 1-2");

        CliResult result = await fixture.Invoke(new OutlineCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Equal("function Main() 1-2\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task OutlineWithSyntaxErrorsExitsOne()
    {
        OutlineResult outline = new() { File = "/work/a.ctrl", Imports = [], Entries = [], Diagnostics = [Diag("E0100")] };
        fixture.Outliner.Setup(item => item.Outline(It.IsAny<string>(), null, It.IsAny<CancellationToken>())).ReturnsAsync(outline);
        fixture.Queries.Setup(item => item.Render(outline, It.IsAny<OutputFormat>())).Returns("errors");

        CliResult result = await fixture.Invoke(new OutlineCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl");

        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task ShowFoundExitsZeroAndPassesWithUsages()
    {
        ShowResult shown = new() { Found = true, Name = "Main", File = "/work/a.ctrl", Text = "function Main()" };
        fixture.Shower.Setup(item => item.Show("/work/a.ctrl", "Main", true, It.IsAny<CancellationToken>())).ReturnsAsync(shown);
        fixture.Queries.Setup(item => item.Render(shown, OutputFormat.Compact)).Returns("function Main()");

        CliResult result = await fixture.Invoke(new ShowCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "Main", "--with-usages");

        Assert.Equal(0, result.Exit);
        Assert.Contains("function Main()", result.Output);
    }

    [Fact]
    public async Task ShowNotFoundExitsOne()
    {
        ShowResult shown = new() { Found = false, Name = "Nope", File = "/work/a.ctrl" };
        fixture.Shower.Setup(item => item.Show(It.IsAny<string>(), "Nope", false, It.IsAny<CancellationToken>())).ReturnsAsync(shown);
        fixture.Queries.Setup(item => item.Render(shown, It.IsAny<OutputFormat>())).Returns("'Nope' is not declared");

        CliResult result = await fixture.Invoke(new ShowCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "Nope");

        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task UsagesFoundExitsZero()
    {
        UsageResult usages = new() { Found = true, Name = "Add" };
        fixture.UsageFinder.Setup(item => item.Find("/work/a.ctrl", "Add", It.IsAny<CancellationToken>())).ReturnsAsync(usages);
        fixture.Queries.Setup(item => item.Render(usages, OutputFormat.Compact)).Returns("a.ctrl:3:1 call");

        CliResult result = await fixture.Invoke(new UsagesCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "Add");

        Assert.Equal(0, result.Exit);
    }

    [Fact]
    public async Task UsagesNotFoundExitsOne()
    {
        UsageResult usages = new() { Found = false, Name = "X" };
        fixture.UsageFinder.Setup(item => item.Find(It.IsAny<string>(), "X", It.IsAny<CancellationToken>())).ReturnsAsync(usages);
        fixture.Queries.Setup(item => item.Render(usages, It.IsAny<OutputFormat>())).Returns("not declared");

        CliResult result = await fixture.Invoke(new UsagesCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "X");

        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task RenameWritesEveryChangedFile()
    {
        RenameResult rename = new() { Success = true, Files = new Dictionary<string, string> { ["/work/a.ctrl"] = "new", ["/work/b.ctrl"] = "new2" }, Originals = new Dictionary<string, string> { ["/work/a.ctrl"] = "o", ["/work/b.ctrl"] = "o2" }, Occurrences = 3 };
        fixture.Renamer.Setup(item => item.Rename("/work/a.ctrl", "Old", "New", It.IsAny<CancellationToken>())).ReturnsAsync(rename);
        fixture.Queries.Setup(item => item.Render(rename, OutputFormat.Compact)).Returns("renamed 3 places in 2 files");

        CliResult result = await fixture.Invoke(new RenameCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "Old", "New");

        Assert.Equal(0, result.Exit);
        fixture.Committer.Verify(item => item.Commit(rename.Files, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RenameDryRunWritesNothing()
    {
        RenameResult rename = new() { Success = true, Files = new Dictionary<string, string> { ["/work/a.ctrl"] = "new" }, Originals = new Dictionary<string, string> { ["/work/a.ctrl"] = "o" } };
        fixture.Renamer.Setup(item => item.Rename(It.IsAny<string>(), "Old", "New", It.IsAny<CancellationToken>())).ReturnsAsync(rename);
        fixture.Queries.Setup(item => item.Render(It.IsAny<RenameResult>(), It.IsAny<OutputFormat>())).Returns("diff");

        CliResult result = await fixture.Invoke(new RenameCommand(fixture.Services.Object), OutputFormat.Human, "--dry-run", "a.ctrl", "Old", "New");

        Assert.Equal(0, result.Exit);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Human")]
    [InlineData("Compact")]
    [InlineData("Json")]
    public async Task RenameDryRunAsksForTheDiffRenderingInEveryFormatAndARealRenameDoesNot(string formatName)
    {
        OutputFormat format = Enum.Parse<OutputFormat>(formatName);
        RenameResult rename = new() { Success = true, Files = new Dictionary<string, string> { ["/work/a.ctrl"] = "new" }, Originals = new Dictionary<string, string> { ["/work/a.ctrl"] = "o" } };
        fixture.Renamer.Setup(item => item.Rename(It.IsAny<string>(), "Old", "New", It.IsAny<CancellationToken>())).ReturnsAsync(rename);
        fixture.Queries.Setup(item => item.Render(It.IsAny<RenameResult>(), format)).Returns("rendered");

        await fixture.Invoke(new RenameCommand(fixture.Services.Object), format, "--dry-run", "a.ctrl", "Old", "New");
        await fixture.Invoke(new RenameCommand(fixture.Services.Object), format, "a.ctrl", "Old", "New");

        fixture.Queries.Verify(item => item.Render(It.Is<RenameResult>(result => result.DryRun), format), Times.Once);
        fixture.Queries.Verify(item => item.Render(It.Is<RenameResult>(result => !result.DryRun), format), Times.Once);
    }

    [Fact]
    public async Task RenameRefusedExitsOneAndWritesNothing()
    {
        RenameResult rename = new() { Success = false, Problem = "collision" };
        fixture.Renamer.Setup(item => item.Rename(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(rename);
        fixture.Queries.Setup(item => item.Render(rename, It.IsAny<OutputFormat>())).Returns("collision");

        CliResult result = await fixture.Invoke(new RenameCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "A", "B");

        Assert.Equal(1, result.Exit);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RenameNeedsThreeArguments()
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new RenameCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "Old"));

    private void EditReturns(EditResult result, Action<EditOperation, bool>? capture = null)
        => fixture.Editor.Setup(item => item.Edit("/work/a.ctrl", It.IsAny<EditOperation>(), It.IsAny<bool>(), It.IsAny<CancellationToken>())).Callback<string, EditOperation, bool, CancellationToken>((_, operation, force, _) => capture?.Invoke(operation, force)).ReturnsAsync(result);

    [Fact]
    public async Task EditReplaceReadsStandardInput()
    {
        EditOperation? seen = null;
        EditReturns(new EditResult { Success = true, Text = "new text", Diff = "d" }, (operation, _) => seen = operation);
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("edited");

        CliResult result = await fixture.InvokeWith(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "replacement text", "default", false, "a.ctrl", "replace", "Add");

        Assert.Equal(0, result.Exit);
        Assert.Equal(EditKind.Replace, seen!.Kind);
        Assert.Equal("Add", seen.Target);
        Assert.Equal("replacement text", seen.Text);
        fixture.Committer.Verify(item => item.Commit(It.Is<IReadOnlyDictionary<string, string>>(files => files["/work/a.ctrl"] == "new text"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("--after", "InsertAfter")]
    [InlineData("--before", "InsertBefore")]
    public async Task EditInsertUsesAfterOrBefore(string flag, string kind)
    {
        EditOperation? seen = null;
        EditReturns(new EditResult { Success = true, Text = "t", Diff = "d" }, (operation, _) => seen = operation);
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("edited");

        await fixture.InvokeWith(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "text", "default", false, "a.ctrl", "insert", flag, "Main");

        Assert.Equal(Enum.Parse<EditKind>(kind), seen!.Kind);
        Assert.Equal("Main", seen.Target);
    }

    [Fact]
    public async Task EditInsertNeedsExactlyOneOfAfterAndBefore()
    {
        await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "insert"));
        await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "insert", "--after", "A", "--before", "B"));
    }

    [Fact]
    public async Task EditDeleteNeedsNoInput()
    {
        EditOperation? seen = null;
        EditReturns(new EditResult { Success = true, Text = "t", Diff = "d" }, (operation, _) => seen = operation);
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("edited");

        await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "delete", "Old");

        Assert.Equal(EditKind.Delete, seen!.Kind);
        Assert.Null(seen.Text);
    }

    [Fact]
    public async Task EditSetTakesTheExpressionFromTheArguments()
    {
        EditOperation? seen = null;
        EditReturns(new EditResult { Success = true, Text = "t", Diff = "d" }, (operation, _) => seen = operation);
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("edited");

        await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "set", "MainWindow.Title", "\"Hello\"");

        Assert.Equal(EditKind.Set, seen!.Kind);
        Assert.Equal("MainWindow.Title", seen.Target);
        Assert.Equal("\"Hello\"", seen.Text);
    }

    [Fact]
    public async Task EditForceIsPassedThrough()
    {
        bool? forced = null;
        EditReturns(new EditResult { Success = true, Text = "t", Diff = "d", Forced = true }, (_, force) => forced = force);
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("edited");

        await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "delete", "Old", "--force");

        Assert.True(forced);
    }

    [Fact]
    public async Task EditRefusedExitsOneAndWritesNothing()
    {
        EditReturns(new EditResult { Success = false, Text = "x", Problem = "introduces errors" });
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("introduces errors");

        CliResult result = await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "delete", "Old");

        Assert.Equal(1, result.Exit);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EditWithNoChangeWritesNothing()
    {
        EditReturns(new EditResult { Success = true, Text = "same", Diff = string.Empty });
        fixture.Queries.Setup(item => item.Render(It.IsAny<EditResult>(), It.IsAny<OutputFormat>())).Returns("no change");

        CliResult result = await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, "a.ctrl", "delete", "Old");

        Assert.Equal(0, result.Exit);
        fixture.Committer.Verify(item => item.Commit(It.IsAny<IReadOnlyDictionary<string, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("frobnicate", "Old")]
    [InlineData("replace")]
    [InlineData("delete")]
    [InlineData("set", "OnlyTarget")]
    public async Task EditWithBadOperationsIsAUsageError(params string[] words)
        => await Assert.ThrowsAsync<UsageException>(async () => await fixture.Invoke(new EditCommand(fixture.Services.Object), OutputFormat.Compact, ["a.ctrl", .. words]));
}
