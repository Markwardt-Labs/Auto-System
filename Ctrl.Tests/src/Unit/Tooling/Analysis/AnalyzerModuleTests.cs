namespace Markwardt.ControlScript.Tests;

public sealed class AnalyzerModuleTests
{
    private readonly ToolingFixture fixture = new();

    [Fact]
    public async Task Loads_the_import_graph_with_the_entry_first_and_dependencies_before_importers()
    {
        fixture.Source.Add("/app/A.ctrl", "import \"B.ctrl\"\nfunction FromA() => FromB()\n");
        fixture.Source.Add("/app/B.ctrl", "function FromB() => 1\n");
        AnalysisResult result = await fixture.Analyze("import \"A.ctrl\"\nfunction Main() => FromA()\n");
        Assert.Equal(["/app/Main.ctrl", "/app/B.ctrl", "/app/A.ctrl"], result.Modules.Select(module => module.Path));
        Assert.Empty(result.Diagnostics);
        Assert.Equal("/app/Main.ctrl", result.Entry.Path);
    }

    [Fact]
    public async Task A_module_imported_twice_is_analyzed_once()
    {
        fixture.Source.Add("/app/Shared.ctrl", "function Shared() => 1\n");
        fixture.Source.Add("/app/A.ctrl", "import \"Shared.ctrl\"\n");
        AnalysisResult result = await fixture.Analyze("import \"A.ctrl\"\nimport \"Shared.ctrl\"\nfunction Main() => Shared()\n");
        Assert.Equal(3, result.Modules.Count);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task An_import_cycle_is_an_error_that_lists_the_cycle()
    {
        fixture.Source.Add("/app/A.ctrl", "import \"Main.ctrl\"\n");
        Diagnostic diagnostic = Assert.Single(await fixture.Diagnostics("import \"A.ctrl\"\n"));
        Assert.Equal("E0401", diagnostic.Code);
        Assert.Contains("Main.ctrl -> A.ctrl -> Main.ctrl", diagnostic.Message);
    }

    [Fact]
    public async Task Errors_in_an_imported_file_carry_that_files_path()
    {
        fixture.Source.Add("/app/Lib.ctrl", "function Broken()\n  Print(missing)\n");
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("import \"Lib.ctrl\"\nfunction Main() => Broken()\n");
        Diagnostic diagnostic = Assert.Single(diagnostics);
        Assert.Equal("/app/Lib.ctrl", diagnostic.Span.File);
        Assert.Equal("E0201", diagnostic.Code);
    }

    [Fact]
    public async Task Syntax_errors_in_an_imported_file_are_reported_with_its_path()
    {
        fixture.Source.Add("/app/Lib.ctrl", "function Broken() {\n}\n");
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("import \"Lib.ctrl\"\n");
        Assert.All(diagnostics, diagnostic => Assert.Equal("/app/Lib.ctrl", diagnostic.Span.File));
        Assert.NotEmpty(diagnostics);
    }

    [Fact]
    public async Task Resolves_extensionless_paths_and_directory_indexes()
    {
        fixture.Source.Add("/app/Util.ctrl", "function Util() => 1\n");
        fixture.Source.Add("/app/Library/Index.ctrl", "function FromIndex() => 2\n");
        AnalysisResult result = await fixture.Analyze("import \"Util\"\nimport \"Library\"\nfunction Main()\n  Print(Util(), FromIndex())\n");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task Resolves_relative_paths_against_the_importing_file()
    {
        fixture.Source.Add("/app/Sub/Inner.ctrl", "import \"../Shared.ctrl\"\nfunction Inner() => Shared()\n");
        fixture.Source.Add("/app/Shared.ctrl", "function Shared() => 1\n");
        AnalysisResult result = await fixture.Analyze("import \"Sub/Inner.ctrl\"\nfunction Main() => Inner()\n");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task A_lib_import_without_a_library_folder_is_reported()
    {
        Diagnostic diagnostic = Assert.Single(await fixture.Diagnostics("import \"lib:Common\"\n"));
        Assert.Equal("E0401", diagnostic.Code);
        Assert.Contains("shared library folder", diagnostic.Message);
    }

    [Fact]
    public async Task A_lib_import_resolves_in_the_library_folder()
    {
        fixture.Source.Add("/lib/Common.ctrl", "function Common() => 1\n");
        AnalysisResult result = await fixture.Tools.Analyzer.Analyze("/app/Main.ctrl", "import \"lib:Common\"\nfunction Main() => Common()\n", new AnalysisOptions { LibraryDirectory = "/lib" });
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task Imported_application_blocks_are_ignored()
    {
        fixture.Source.Add("/app/Lib.ctrl", "application\n  Name: \"Lib\"\n  KeepAlive: true\n");
        AnalysisResult result = await fixture.Analyze("import \"Lib.ctrl\"\n\napplication\n  Name: \"Entry\"\n");
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public async Task Private_names_are_not_exported()
    {
        fixture.Source.Add("/app/Lib.ctrl", "private function Hidden() => 1\nfunction Shown() => 2\n");
        Assert.Contains("E0201", await fixture.Codes("import \"Lib.ctrl\"\nfunction Main()\n  Print(Hidden())\n"));
        Assert.Empty(await fixture.Codes("import \"Lib.ctrl\"\nfunction Main()\n  Print(Shown())\n"));
    }

    [Fact]
    public async Task Imported_enumerations_and_records_are_usable_as_types()
    {
        fixture.Source.Add("/app/Lib.ctrl", "enumeration Mode\n  Fast\n  Slow\n\nrecord Job\n  Name: Text\n");
        string text = "import \"Lib.ctrl\"\nstate mode: Mode = .Fast\nfunction Main(job: Job)\n  Print(job.Name, mode)\n";
        Assert.Empty(await fixture.Codes(text));
        Assert.Contains("E0205", await fixture.Codes("import \"Lib.ctrl\"\nfunction Main(job: Job)\n  Print(job.Nme)\n"));
    }

    [Fact]
    public async Task An_unreadable_entry_is_one_error()
    {
        AnalysisResult result = await fixture.Tools.Analyzer.Analyze("/app/Nothing.ctrl");
        Assert.Equal("E0401", Assert.Single(result.Diagnostics).Code);
        Assert.True(result.HasErrors);
    }

    [Fact]
    public async Task Reads_the_entry_from_the_module_source_and_ignores_a_byte_order_mark()
    {
        fixture.Source.Add("/app/Bom.ctrl", "﻿function Main() => 1\n");
        Assert.Empty((await fixture.Tools.Analyzer.Analyze("/app/Bom.ctrl")).Diagnostics);
    }

    [Fact]
    public async Task An_overlay_stands_in_for_a_file_on_disk()
    {
        fixture.Source.Add("/app/Lib.ctrl", "function Shown() => 2\n");
        fixture.Source.Add("/app/Main.ctrl", "import \"Lib.ctrl\"\nfunction Main() => Shown()\n");
        AnalysisOptions options = new() { Overlays = new Dictionary<string, string> { ["/app/Lib.ctrl"] = "function Other() => 2\n" } };
        AnalysisResult result = await fixture.Tools.Analyzer.Analyze("/app/Main.ctrl", options);
        Assert.Equal("E0201", Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public async Task Find_returns_a_module_by_path()
    {
        AnalysisResult result = await fixture.Analyze("function Main() => 1\n");
        Assert.NotNull(result.Find("/app/Main.ctrl"));
        Assert.Null(result.Find("/app/Other.ctrl"));
    }

    [Fact]
    public async Task Records_symbols_and_references_for_the_tools()
    {
        AnalysisResult result = await fixture.Analyze("function Add(first)\n  first\nfunction Main()\n  Add(1)\n");
        ModuleInfo module = result.Entry;
        Symbol add = module.TopLevel["Add"];
        Assert.Equal(SymbolKind.Function, add.Kind);
        Assert.Equal(["first"], add.Members.Keys);
        Assert.Equal([ReferenceKind.Declaration, ReferenceKind.Call], module.References.Where(reference => ReferenceEquals(reference.Symbol, add)).Select(reference => reference.Kind));
        Assert.Contains(module.References, reference => reference.Symbol.Name == "first" && reference.Kind == ReferenceKind.Read);
    }

    [Fact]
    public async Task Marks_states_that_are_written()
    {
        AnalysisResult result = await fixture.Analyze("state count = 0\nstate other = 0\nfunction Bump()\n  count += 1\n");
        Assert.True(result.Entry.TopLevel["count"].IsWritten);
        Assert.False(result.Entry.TopLevel["other"].IsWritten);
    }

    [Fact]
    public async Task Exports_exclude_private_names_and_imports()
    {
        fixture.Source.Add("/app/Lib.ctrl", "private function Hidden() => 1\nfunction Shown() => 2\n");
        AnalysisResult result = await fixture.Analyze("import \"Lib.ctrl\"\nfunction Main() => Shown()\n");
        Assert.Equal(["Main"], result.Entry.Exports.Select(symbol => symbol.Name));
        Assert.Equal(["Shown"], result.Find("/app/Lib.ctrl")!.Exports.Select(symbol => symbol.Name));
    }

    [Fact]
    public async Task Runs_every_check_twice_so_facts_found_later_apply_earlier()
        => Assert.Contains("E0304", await fixture.Codes("derive next = Fetch()\nfunction Fetch()\n  FileSystem.ReadText(\"a\")\n"));
}
