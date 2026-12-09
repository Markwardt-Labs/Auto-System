#pragma warning disable CA1416 // Unix file modes exist on Linux, the only platform the tests run on

namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class ToolingFileTests
{
    private readonly ToolingExamples examples = new();

    private async Task<string> CopyModules(TemporaryFolder folder)
    {
        string target = folder.Combine("Modules");
        Directory.CreateDirectory(Path.Combine(target, "Shared"));
        string source = Path.Combine(examples.Directory, "Language", "Modules");
        foreach (string file in Directory.GetFiles(source, "*.ctrl", SearchOption.AllDirectories))
        {
            string destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            await File.WriteAllTextAsync(destination, await File.ReadAllTextAsync(file));
        }

        return target;
    }

    [Fact]
    public async Task Renames_across_real_files_and_writes_them_atomically()
    {
        using HostFixture host = new();
        using TemporaryFolder folder = new();
        string modules = await CopyModules(folder);
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        string geometry = Path.Combine(modules, "Geometry.ctrl");
        RenameResult result = await tools.Renamer.Rename(geometry, "Area", "SurfaceArea");
        Assert.True(result.Success, result.Problem);
        Assert.Equal([geometry, Path.Combine(modules, "Main.ctrl")], result.Files.Keys.Order(StringComparer.Ordinal));
        await tools.Committer.Commit(result.Files);
        Assert.Contains("function SurfaceArea(", await File.ReadAllTextAsync(geometry));
        Assert.Contains("SurfaceArea(", await File.ReadAllTextAsync(Path.Combine(modules, "Main.ctrl")));
        Assert.DoesNotContain("Area(", (await File.ReadAllTextAsync(Path.Combine(modules, "Main.ctrl"))).Replace("SurfaceArea(", string.Empty, StringComparison.Ordinal).Replace("TotalArea(", string.Empty, StringComparison.Ordinal));
        AnalysisResult after = await tools.Analyzer.Analyze(Path.Combine(modules, "Main.ctrl"));
        Assert.DoesNotContain(after.Diagnostics, diagnostic => diagnostic.Code is "E0201" or "E0206");
    }

    [Fact]
    public async Task A_rewritten_executable_script_stays_executable_and_its_link_stays_a_link()
    {
        using HostFixture host = new();
        using TemporaryFolder folder = new();
        string script = Path.Combine(folder.Path, "Tool.ctrl");
        string link = Path.Combine(folder.Path, "tool");
        await File.WriteAllTextAsync(script, "Print(1)\n");
        UnixFileMode mode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.OtherExecute;
        File.SetUnixFileMode(script, mode);
        File.CreateSymbolicLink(link, script);
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());

        await tools.Committer.Commit(new Dictionary<string, string> { [link] = "Print(2)\n" });

        Assert.Equal("Print(2)\n", await File.ReadAllTextAsync(script));
        Assert.Equal(mode, File.GetUnixFileMode(script));
        Assert.Equal(script, new FileInfo(link).LinkTarget);
    }

    [Fact]
    public async Task Renaming_in_a_library_subfolder_updates_the_scripts_beside_it_without_a_repository()
    {
        using HostFixture host = new();
        using TemporaryFolder folder = new();
        string app = Path.Combine(folder.Path, "Project", "App.ctrl");
        string kit = Path.Combine(folder.Path, "Project", "Kit", "Parts.ctrl");
        Directory.CreateDirectory(Path.GetDirectoryName(kit)!);
        await File.WriteAllTextAsync(kit, "component Badge(label: String)\n  Text label\n");
        await File.WriteAllTextAsync(app, "import Badge from \"Kit/Parts\"\n\nwindow MainWindow\n  Badge(\"a\")\n");
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());

        RenameResult result = await tools.Renamer.Rename(kit, "Badge", "Chip");

        Assert.True(result.Success, result.Problem);
        Assert.Equal([app, kit], result.Files.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("import Chip from", result.Files[app]);
        Assert.Contains("  Chip(\"a\")", result.Files[app]);
    }

    [Fact]
    public void The_search_for_importers_stops_below_a_folder_that_holds_no_scripts()
    {
        using TemporaryFolder folder = new();
        string scripts = Path.Combine(folder.Path, "unrelated", "Project");
        Directory.CreateDirectory(Path.Combine(scripts, "Kit"));
        File.WriteAllText(Path.Combine(scripts, "App.ctrl"), "constant a = 1\n");
        File.WriteAllText(Path.Combine(scripts, "Kit", "Parts.ctrl"), "constant b = 2\n");

        Assert.Equal(scripts, new ScriptCatalog().Root(Path.Combine(scripts, "Kit", "Parts.ctrl")));
        Assert.Equal(scripts, new ScriptCatalog().Root(Path.Combine(scripts, "App.ctrl")));
    }

    [Fact]
    public async Task Finds_importers_of_a_file_in_a_subfolder_by_searching_from_the_repository_root()
    {
        using HostFixture host = new();
        using TemporaryFolder folder = new();
        string modules = await CopyModules(folder);
        Directory.CreateDirectory(Path.Combine(folder.Path, ".git"));
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        UsageResult usages = await tools.Usages.Find(Path.Combine(modules, "Shared", "Strings.ctrl"), "Slugify");
        Assert.True(usages.Found);
        Assert.Contains(usages.Usages, usage => usage.File == Path.Combine(modules, "Main.ctrl"));
    }

    [Fact]
    public async Task Shows_and_outlines_every_example()
    {
        using HostFixture host = new();
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        foreach (string file in examples.Files)
        {
            OutlineResult outline = await tools.Outliner.Outline(file);
            Assert.True(outline.Diagnostics.Count == 0, examples.Relative(file));
            string[] lines = (await File.ReadAllTextAsync(file)).Split('\n');
            foreach (OutlineEntry entry in outline.Entries.Where(entry => entry.Kind is "function" or "record" or "enumeration" or "window" or "component"))
            {
                ShowResult shown = await tools.Shower.Show(file, entry.Path);
                Assert.True(shown.Found, $"{examples.Relative(file)} {entry.Path}");
                Assert.Equal(string.Join('\n', lines[(entry.StartLine - 1)..entry.EndLine]).TrimEnd(), shown.Text);
                Assert.True(entry.StartLine <= entry.EndLine);
            }
        }
    }

    [Fact]
    public async Task Outlines_the_todo_example_with_its_named_nodes()
    {
        using HostFixture host = new();
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        OutlineResult outline = await tools.Outliner.Outline(Path.Combine(examples.Directory, "Todo.ctrl"));
        Assert.Contains(outline.Entries, entry => entry is { Kind: "record", Name: "TodoItem" } && entry.Fields.Contains("Identifier: Integer key"));
        OutlineEntry window = outline.Entries.Single(entry => entry.Kind == "window");
        Assert.NotEmpty(window.Nodes);
    }

    [Fact]
    public async Task Commits_all_files_or_none()
    {
        using TemporaryFolder folder = new();
        string first = folder.Write("First.ctrl", "one\n");
        string second = folder.Write("Second.ctrl", "two\n");
        IFileCommitter committer = new FileCommitter();
        await committer.Commit(new Dictionary<string, string> { [first] = "1\n", [second] = "2\n" });
        Assert.Equal("1\n", await File.ReadAllTextAsync(first));
        Assert.Equal("2\n", await File.ReadAllTextAsync(second));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
    }

    [Fact]
    public async Task A_failed_commit_leaves_every_file_as_it_was()
    {
        using TemporaryFolder folder = new();
        string first = folder.Write("First.ctrl", "one\n");
        string missing = folder.Combine("Missing.ctrl");
        IFileCommitter committer = new FileCommitter();
        await Assert.ThrowsAnyAsync<IOException>(async () => await committer.Commit(new Dictionary<string, string> { [first] = "1\n", [missing] = "2\n" }));
        Assert.Equal("one\n", await File.ReadAllTextAsync(first));
        Assert.Empty(Directory.GetFiles(folder.Path, "*.tmp"));
    }

    [Fact]
    public async Task The_script_catalog_lists_scripts_recursively_in_path_order()
    {
        using TemporaryFolder folder = new();
        folder.Write("B.ctrl", string.Empty);
        folder.Write("A/C.ctrl", string.Empty);
        folder.Write("A/Notes.txt", string.Empty);
        IScriptCatalog catalog = new ScriptCatalog();
        Assert.Equal([folder.Combine("A", "C.ctrl"), folder.Combine("B.ctrl")], await catalog.List(folder.Path));
        Assert.Empty(await catalog.List(folder.Combine("Nothing")));
    }

    [Fact]
    public void The_script_catalog_roots_at_the_nearest_git_folder_or_the_files_own_folder()
    {
        using TemporaryFolder folder = new();
        folder.Write("Project/src/Main.ctrl", string.Empty);
        IScriptCatalog catalog = new ScriptCatalog();
        string file = folder.Combine("Project", "src", "Main.ctrl");
        Assert.Equal(folder.Combine("Project", "src"), catalog.Root(file));
        Directory.CreateDirectory(folder.Combine("Project", ".git"));
        Assert.Equal(folder.Combine("Project"), catalog.Root(file));
    }

    [Fact]
    public async Task Fixes_a_real_file_end_to_end()
    {
        using HostFixture host = new();
        using TemporaryFolder folder = new();
        string file = folder.Write("Fix.ctrl", "state Count = 0\nwindow Main\n  Text \"x\"\n    Colour: #fff\n");
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        FixResult result = await tools.Fixer.Fix(file, await File.ReadAllTextAsync(file));
        Assert.Equal("state count = 0\nwindow Main\n  Text \"x\"\n    Color: #fff\n", result.Text);
        Assert.Empty(result.Remaining);
    }

    [Fact]
    public async Task An_edit_on_a_real_file_is_formatted_and_validated()
    {
        using HostFixture host = new();
        using TemporaryFolder folder = new();
        string file = folder.Write("Edit.ctrl", await File.ReadAllTextAsync(Path.Combine(examples.Directory, "Counter.ctrl")));
        IToolingServices tools = new IToolingServices.Factory().Create(host.Registry, new FileModuleSource(), new ScriptCatalog());
        OutlineResult outline = await tools.Outliner.Outline(file);
        OutlineEntry window = outline.Entries.Single(entry => entry.Kind == "window");
        EditResult result = await tools.Editor.Edit(file, new EditOperation { Kind = EditKind.Set, Target = $"{window.Name}.Title", Text = "\"Renamed\"" });
        Assert.True(result.Success);
        Assert.Contains("Title: \"Renamed\"", result.Text);
    }
}
