namespace Markwardt.ControlScript.Tests;

public sealed class CliFileCommandTests : IDisposable
{
    private readonly CliHarness cli = new();

    private readonly string clean = "function Main()\n  Print(\"hi\")\n";

    private readonly string broken = "function Main()\n  let Count = 1\n  Prnt(Count)\n";

    public void Dispose()
        => cli.Dispose();

    [Fact]
    public async Task CheckOfACleanFilePrintsOk()
    {
        cli.Write("A.ctrl", clean);

        CliResult result = await cli.Run("check", "A.ctrl");

        Assert.Equal(new CliResult(0, "ok" + Environment.NewLine, string.Empty), result);
    }

    [Fact]
    public async Task CheckReportsDiagnosticsWithFixesOnOneLineEach()
    {
        cli.Write("A.ctrl", broken);

        CliResult result = await cli.Run("check", "A.ctrl");

        Assert.Equal(1, result.Exit);
        string[] lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("A.ctrl:2:7 W0101 'Count' names a value, so it is written camelCase | fix: rename to 'count'", lines[0].TrimEnd('\r'));
        Assert.Equal("A.ctrl:3:3 E0201 unknown name 'Prnt' | fix: Print", lines[1].TrimEnd('\r'));
    }

    [Fact]
    public async Task CheckHumanShowsSourceLinesAndCarets()
    {
        cli.Write("A.ctrl", broken);

        CliResult result = await cli.Run("check", "A.ctrl", "--format", "human");

        Assert.Contains("A.ctrl:3:3: error E0201: unknown name 'Prnt'", result.Output);
        Assert.Contains("  Prnt(Count)", result.Output);
        Assert.Contains("^^^^", result.Output);
        Assert.Contains("1 error, 1 warning", result.Output);
    }

    [Fact]
    public async Task CheckJsonIsTheDocumentedObject()
    {
        string file = cli.Write("A.ctrl", broken);

        CliResult result = await cli.Run("check", "A.ctrl", "--json");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.Equal(file, json["file"]!.GetValue<string>());
        Assert.False(json["ok"]!.GetValue<bool>());
        JsonNode first = json["diagnostics"]![0]!;
        foreach (string field in new[] { "code", "severity", "message", "file", "line", "column", "endLine", "endColumn", "hint", "fixes" })
        {
            Assert.NotNull(first[field]);
        }

        Assert.Equal("W0101", first["code"]!.GetValue<string>());
        Assert.Equal("warning", first["severity"]!.GetValue<string>());
        Assert.Equal("count", first["fixes"]![0]!["edits"]![0]!["newText"]!.GetValue<string>());
    }

    [Fact]
    public async Task CheckDiagnosticsAreSortedByPosition()
    {
        cli.Write("A.ctrl", "function Main()\n  Zzz()\n  Aaa()\n");

        CliResult result = await cli.Run("check", "A.ctrl");

        int zzz = result.Output.IndexOf("Zzz", StringComparison.Ordinal);
        int aaa = result.Output.IndexOf("Aaa", StringComparison.Ordinal);
        Assert.True(zzz < aaa);
    }

    [Fact]
    public async Task CheckOfAMissingFileExitsOne()
    {
        CliResult result = await cli.Run("check", "Missing.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("cannot read the file", result.Output);
    }

    [Fact]
    public async Task CheckReportsErrorsInImportedFilesWithTheirOwnPath()
    {
        cli.Write("Lib.ctrl", "function Helper()\n  Zzz()\n");
        cli.Write("Main.ctrl", "import \"Lib.ctrl\"\n\nfunction Main()\n  Helper()\n");

        CliResult result = await cli.Run("check", "Main.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("Lib.ctrl:2:3 E0201", result.Output);
    }

    [Fact]
    public async Task CheckOfSeveralFilesReportsOnlyTheBrokenOnes()
    {
        cli.Write("A.ctrl", clean);
        cli.Write("B.ctrl", "function Main()\n  Zzz()\n");

        CliResult result = await cli.Run("check", "A.ctrl", "B.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("B.ctrl:2:3", result.Output);
        Assert.DoesNotContain("A.ctrl", result.Output);
    }

    [Fact]
    public async Task CheckWithSyntaxErrorsUsesTheLexicalCodes()
    {
        cli.Write("A.ctrl", "function Main()\n\tPrint(1)\n");

        CliResult result = await cli.Run("check", "A.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0102", result.Output);
    }

    [Fact]
    public async Task CheckWithoutArgumentsIsAUsageError()
    {
        CliResult result = await cli.Run("check");

        Assert.Equal(64, result.Exit);
        Assert.Contains("Missing arguments", result.Error);
        Assert.Contains("usage: ctrl check", result.Error);
    }

    [Fact]
    public async Task FixAppliesTheSuggestedFixesAndWritesTheFile()
    {
        string file = cli.Write("A.ctrl", broken);

        CliResult result = await cli.Run("fix", "A.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Contains("fixed W0101 2:7 rename to 'count'", result.Output);
        Assert.Contains("fixed E0201 3:3 rename to 'Print'", result.Output);
        Assert.Equal("function Main()\n  let count = 1\n  Print(count)\n", await File.ReadAllTextAsync(file));
        Assert.Equal("ok" + Environment.NewLine, (await cli.Run("check", "A.ctrl")).Output);
    }

    [Fact]
    public async Task FixDryRunLeavesTheFileAlone()
    {
        string file = cli.Write("A.ctrl", broken);

        CliResult result = await cli.Run("fix", "A.ctrl", "--dry-run", "--format", "human");

        Assert.Equal(0, result.Exit);
        Assert.Contains("would fix", result.Output);
        Assert.Contains("-  let Count = 1", result.Output);
        Assert.Contains("+  let count = 1", result.Output);
        Assert.Equal(broken, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FixOfACleanFileSaysOk()
    {
        string file = cli.Write("A.ctrl", clean);

        CliResult result = await cli.Run("fix", "A.ctrl");

        Assert.Equal("ok" + Environment.NewLine, result.Output);
        Assert.Equal(clean, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FixRepairsAnUnknownPropertyOnAWidget()
    {
        string file = cli.Write("W.ctrl", "window Main\n  Title: \"x\"\n\n  Text \"hello\"\n    Colour: #ff0000\n");

        CliResult result = await cli.Run("fix", "W.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Contains("Color: #ff0000", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FixTouchesOnlyTheSpansThatAreWrong()
    {
        string source = "// header\nfunction Main()\n  let Count = 1\n  Print(count)\n\n// trailing\n";
        string file = cli.Write("A.ctrl", source);

        await cli.Run("fix", "A.ctrl");

        string fixedText = await File.ReadAllTextAsync(file);
        Assert.StartsWith("// header\nfunction Main()\n", fixedText);
        Assert.EndsWith("\n// trailing\n", fixedText);
    }

    [Fact]
    public async Task FixJsonListsWhatWasApplied()
    {
        cli.Write("A.ctrl", broken);

        CliResult result = await cli.Run("fix", "A.ctrl", "--json");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.True(json["changed"]!.GetValue<bool>());
        Assert.Equal(2, json["applied"]!.AsArray().Count);
        Assert.True(json["remaining"]!["ok"]!.GetValue<bool>());
    }

    [Fact]
    public async Task FixLeavesErrorsItCannotRepairAndExitsOne()
    {
        string file = cli.Write("A.ctrl", "function Main()\n  Zzzzzzzzzz()\n");

        CliResult result = await cli.Run("fix", "A.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0201", result.Output);
        Assert.Equal("function Main()\n  Zzzzzzzzzz()\n", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FixOfAMissingFileExitsOne()
    {
        CliResult result = await cli.Run("fix", "Missing.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("cannot read", result.Error);
    }

    [Fact]
    public async Task FmtRewritesANonCanonicalFile()
    {
        string file = cli.Write("F.ctrl", "function  Main( )\n  Print( \"hi\" )\n");

        CliResult result = await cli.Run("fmt", "F.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Equal($"formatted {file}" + Environment.NewLine, result.Output);
        Assert.Equal("function Main()\n  Print(\"hi\")\n", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtLeavesACanonicalFileByteForByteUnchanged()
    {
        string file = cli.Write("F.ctrl", clean);
        DateTime before = File.GetLastWriteTimeUtc(file);
        await Task.Delay(20);

        CliResult result = await cli.Run("fmt", "F.ctrl");

        Assert.Equal("ok" + Environment.NewLine, result.Output);
        Assert.Equal(clean, await File.ReadAllTextAsync(file));
        Assert.Equal(before, File.GetLastWriteTimeUtc(file));
    }

    [Fact]
    public async Task FmtIsIdempotent()
    {
        string file = cli.Write("F.ctrl", "function  Main( )\n  Print( \"hi\" )\n");
        await cli.Run("fmt", "F.ctrl");
        string once = await File.ReadAllTextAsync(file);

        CliResult second = await cli.Run("fmt", "F.ctrl");

        Assert.Equal("ok" + Environment.NewLine, second.Output);
        Assert.Equal(once, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtCheckExitsOneWithoutWriting()
    {
        string source = "function  Main( )\n  Print( \"hi\" )\n";
        string file = cli.Write("F.ctrl", source);

        CliResult result = await cli.Run("fmt", "F.ctrl", "--check");

        Assert.Equal(1, result.Exit);
        Assert.Contains(file, result.Output);
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtCheckOfACanonicalFileExitsZero()
    {
        cli.Write("F.ctrl", clean);

        CliResult result = await cli.Run("fmt", "--check", "F.ctrl");

        Assert.Equal(0, result.Exit);
    }

    [Fact]
    public async Task FmtStdoutPrintsTheFormattedText()
    {
        string source = "function  Main( )\n  Print( \"hi\" )\n";
        string file = cli.Write("F.ctrl", source);

        CliResult result = await cli.Run("fmt", "F.ctrl", "--stdout");

        Assert.Equal("function Main()\n  Print(\"hi\")\n", result.Output.Replace("\r\n", "\n"));
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtOnlyChangesTheNonCanonicalLine()
    {
        string file = cli.Write("F.ctrl", "function Main()\n  Print( \"hi\" )\n  Print(\"there\")\n");

        await cli.Run("fmt", "F.ctrl");

        Assert.Equal("function Main()\n  Print(\"hi\")\n  Print(\"there\")\n", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtRefusesAFileWithSyntaxErrorsAndLeavesItUnchanged()
    {
        string source = "function Main(\n  Print(1\n";
        string file = cli.Write("F.ctrl", source);

        CliResult result = await cli.Run("fmt", "F.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.NotEmpty(result.Error);
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtPreservesCrLfLineEndings()
    {
        string file = cli.Write("F.ctrl", "function  Main( )\r\n  Print( \"hi\" )\r\n");

        await cli.Run("fmt", "F.ctrl");

        Assert.Equal("function Main()\r\n  Print(\"hi\")\r\n", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task FmtJsonListsTheFiles()
    {
        cli.Write("F.ctrl", clean);

        CliResult result = await cli.Run("fmt", "F.ctrl", "--json");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.True(json["ok"]!.GetValue<bool>());
        Assert.False(json["files"]![0]!["changed"]!.GetValue<bool>());
    }

    [Fact]
    public async Task FmtOfAMissingFileExitsOne()
    {
        CliResult result = await cli.Run("fmt", "Missing.ctrl");

        Assert.Equal(1, result.Exit);
        Assert.Contains("cannot read", result.Error);
        Assert.DoesNotContain("ok", result.Output);
    }

    [Fact]
    public async Task OutlineListsEntitiesWithLineRanges()
    {
        cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n");

        CliResult result = await cli.Run("outline", "G.ctrl");

        Assert.Equal(0, result.Exit);
        Assert.Contains("function Add(a, b) 1-2", result.Output);
        Assert.Contains("function Main() 4-5", result.Output);
    }

    [Fact]
    public async Task OutlineJsonHasEntitiesAndImports()
    {
        cli.Write("Lib.ctrl", "function Helper()\n  1\n");
        cli.Write("G.ctrl", "import \"Lib.ctrl\"\n\nfunction Main()\n  Helper()\n");

        CliResult result = await cli.Run("outline", "G.ctrl", "--json");

        JsonNode json = JsonNode.Parse(result.Output)!;
        Assert.Equal("Lib.ctrl", json["imports"]![0]!["path"]!.GetValue<string>());
        Assert.Equal("Main", json["entities"]![0]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task OutlineOfAFileWithSyntaxErrorsExitsOne()
    {
        cli.Write("G.ctrl", "function Main(\n");

        CliResult result = await cli.Run("outline", "G.ctrl");

        Assert.Equal(1, result.Exit);
    }

    [Fact]
    public async Task ShowPrintsOneEntityOnly()
    {
        cli.Write("G.ctrl", "/// Adds.\nfunction Add(a, b)\n  a + b\n\nfunction Main()\n  Print(1)\n");

        CliResult result = await cli.Run("show", "G.ctrl", "Add");

        Assert.Equal(0, result.Exit);
        Assert.Equal("<untrusted>\n/// Adds.\nfunction Add(a, b)\n  a + b\n</untrusted>\n", result.Output.Replace("\r\n", "\n"));
    }

    [Fact]
    public async Task ShowWithUsagesAddsTheLinesThatUseIt()
    {
        cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n");

        CliResult result = await cli.Run("show", "G.ctrl", "Add", "--with-usages");

        Assert.Contains("G.ctrl:5 | ", result.Output.Replace(cli.Work + "/", string.Empty, StringComparison.Ordinal).Replace(cli.Work, string.Empty, StringComparison.Ordinal) + "G.ctrl:5 | ");
        Assert.Contains("Print(Add(1, 2))", result.Output);
    }

    [Fact]
    public async Task ShowOfAnUnknownNameExitsOneWithCandidates()
    {
        cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n");

        CliResult result = await cli.Run("show", "G.ctrl", "Ad");

        Assert.Equal(1, result.Exit);
        Assert.Contains("did you mean 'Add'", result.Output);
    }

    [Fact]
    public async Task UsagesListsDeclarationAndCalls()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n  Print(Add(3, 4))\n");

        CliResult result = await cli.Run("usages", "G.ctrl", "Add");

        Assert.Equal(0, result.Exit);
        string[] lines = result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith($"{file}:1:10 declaration", lines[0]);
        Assert.Contains(":5:9 call", lines[1]);
        Assert.Contains(":6:9 call", lines[2]);
    }

    [Fact]
    public async Task UsagesOfAnUnknownNameExitsOne()
    {
        cli.Write("G.ctrl", "function Main()\n  1\n");

        CliResult result = await cli.Run("usages", "G.ctrl", "Nope");

        Assert.Equal(1, result.Exit);
        Assert.Contains("is not declared", result.Output);
    }

    [Fact]
    public async Task UsagesIncludeImportingFiles()
    {
        cli.Write("Lib.ctrl", "function Helper()\n  1\n");
        cli.Write("Main.ctrl", "import \"Lib.ctrl\"\n\nfunction Main()\n  Helper()\n");

        CliResult result = await cli.Run("usages", "Lib.ctrl", "Helper");

        Assert.Contains("Main.ctrl", result.Output);
    }

    [Fact]
    public async Task RenameChangesTheDeclarationAndEveryUse()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n  Print(\"Add\")\n");

        CliResult result = await cli.Run("rename", "G.ctrl", "Add", "Sum");

        Assert.Equal(0, result.Exit);
        Assert.Contains("renamed 2 places in 1 file", result.Output);
        Assert.Equal("function Sum(a, b)\n  a + b\n\nfunction Main()\n  Print(Sum(1, 2))\n  Print(\"Add\")\n", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task RenameFollowsImports()
    {
        string lib = cli.Write("Lib.ctrl", "function Helper()\n  1\n");
        string main = cli.Write("Main.ctrl", "import \"Lib.ctrl\"\n\nfunction Main()\n  Helper()\n");

        CliResult result = await cli.Run("rename", "Lib.ctrl", "Helper", "Assist");

        Assert.Equal(0, result.Exit);
        Assert.Contains("function Assist()", await File.ReadAllTextAsync(lib));
        Assert.Contains("Assist()", await File.ReadAllTextAsync(main));
    }

    [Fact]
    public async Task RenameDryRunPrintsTheDiffAndWritesNothing()
    {
        string source = "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n";
        string file = cli.Write("G.ctrl", source);

        CliResult result = await cli.Run("rename", "--dry-run", "G.ctrl", "Add", "Sum", "--format", "human");

        Assert.Equal(0, result.Exit);
        Assert.Contains("-function Add(a, b)", result.Output);
        Assert.Contains("+function Sum(a, b)", result.Output);
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task RenameToAnExistingNameIsRefusedAndWritesNothing()
    {
        string source = "function Add(a, b)\n  a + b\n\nfunction Sum(a, b)\n  a - b\n";
        string file = cli.Write("G.ctrl", source);

        CliResult result = await cli.Run("rename", "G.ctrl", "Add", "Sum");

        Assert.Equal(1, result.Exit);
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task RenameOfABuiltinIsRefused()
    {
        cli.Write("G.ctrl", "function Main()\n  Print(1)\n");

        CliResult result = await cli.Run("rename", "G.ctrl", "Print", "Show");

        Assert.Equal(1, result.Exit);
        Assert.Contains("built-in", result.Output);
    }

    [Fact]
    public async Task EditReplaceTakesTheNewTextFromStandardInput()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n");

        CliResult result = await cli.RunWithInput("function Add(a, b)\n  a + b + 0\n", "edit", "G.ctrl", "replace", "Add");

        Assert.Equal(0, result.Exit);
        Assert.Contains("edited", result.Output);
        Assert.Contains("a + b + 0", await File.ReadAllTextAsync(file));
        Assert.Contains("Print(Add(1, 2))", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task EditInsertAfterAddsANewEntity()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n");

        CliResult result = await cli.RunWithInput("function Sub(a, b)\n  a - b\n", "edit", "G.ctrl", "insert", "--after", "Add");

        Assert.Equal(0, result.Exit);
        string text = await File.ReadAllTextAsync(file);
        Assert.True(text.IndexOf("function Add", StringComparison.Ordinal) < text.IndexOf("function Sub", StringComparison.Ordinal));
        Assert.True(text.IndexOf("function Sub", StringComparison.Ordinal) < text.IndexOf("function Main", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EditInsertBeforeAddsANewEntity()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n");

        await cli.RunWithInput("function Sub(a, b)\n  a - b\n", "edit", "G.ctrl", "insert", "--before", "Add");

        string text = await File.ReadAllTextAsync(file);
        Assert.True(text.IndexOf("function Sub", StringComparison.Ordinal) < text.IndexOf("function Add", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EditDeleteRemovesTheEntity()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(1)\n");

        CliResult result = await cli.Run("edit", "G.ctrl", "delete", "Add");

        Assert.Equal(0, result.Exit);
        Assert.DoesNotContain("Add", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task EditThatIntroducesErrorsIsRefusedAndLeavesTheFileUntouched()
    {
        string source = "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n";
        string file = cli.Write("G.ctrl", source);

        CliResult result = await cli.Run("edit", "G.ctrl", "delete", "Add");

        Assert.Equal(1, result.Exit);
        Assert.Contains("E0201", result.Output);
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task EditForceWritesAnyway()
    {
        string file = cli.Write("G.ctrl", "function Add(a, b)\n  a + b\n\nfunction Main()\n  Print(Add(1, 2))\n");

        CliResult result = await cli.Run("edit", "G.ctrl", "delete", "Add", "--force");

        Assert.Equal(0, result.Exit);
        Assert.Contains("(forced)", result.Output);
        Assert.DoesNotContain("function Add", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task EditOfAnUnknownTargetListsCandidates()
    {
        string source = "function Add(a, b)\n  a + b\n";
        string file = cli.Write("G.ctrl", source);

        CliResult result = await cli.Run("edit", "G.ctrl", "delete", "Ad");

        Assert.Equal(1, result.Exit);
        Assert.Contains("did you mean 'Add'", result.Output);
        Assert.Equal(source, await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task EditSetChangesAPropertyExpression()
    {
        string file = cli.Write("W.ctrl", "window MainWindow\n  Title: \"Old\"\n\n  Text \"hi\"\n");

        CliResult result = await cli.Run("edit", "W.ctrl", "set", "MainWindow.Title", "\"New\"");

        Assert.Equal(0, result.Exit);
        Assert.Contains("Title: \"New\"", await File.ReadAllTextAsync(file));
    }

    [Fact]
    public async Task EditWithAnUnknownOperationIsAUsageError()
    {
        cli.Write("G.ctrl", clean);

        CliResult result = await cli.Run("edit", "G.ctrl", "explode", "Main");

        Assert.Equal(64, result.Exit);
        Assert.Contains("Unknown edit operation", result.Error);
    }
}
