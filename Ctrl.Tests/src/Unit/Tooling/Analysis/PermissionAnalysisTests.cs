namespace Markwardt.ControlScript.Tests;

public sealed class PermissionAnalysisTests
{
    private readonly ToolingFixture fixture = new();

    private async Task<PermissionReport> Report(string text)
        => (await fixture.Analyze(text)).Permissions;

    [Fact]
    public async Task Collects_the_permissions_from_registry_annotations()
    {
        PermissionReport report = await Report("function Main()\n  Process.Run([\"ls\"])\n  FileSystem.ReadText(\"a\")\n  Http.Get(\"https://example.org\")\n");
        Assert.Equal(["Network", "ReadFiles", "Shell"], report.Required);
        Assert.Contains(report.Needs, need => need.Source == "Process.Run" && need.Permission == "Shell");
    }

    [Fact]
    public async Task Falls_back_to_the_library_table_when_a_function_has_no_annotation()
    {
        PermissionReport report = await Report("function Main()\n  Accessibility.Find(\"a\")\n  DataStore.Get(\"a\")\n  System.Reboot()\n");
        Assert.Equal(["Power", "ReadStore", "ReadWindows"], report.Required);
    }

    [Fact]
    public async Task Without_declared_permissions_nothing_is_missing()
    {
        PermissionReport report = await Report("function Main()\n  Process.Run([\"ls\"])\n");
        Assert.Null(report.Declared);
        Assert.Empty(report.Missing);
        Assert.DoesNotContain("W0411", await fixture.Codes("function Main()\n  Process.Run([\"ls\"])\n"));
    }

    [Fact]
    public async Task Declared_permissions_are_read_from_the_application_block()
    {
        PermissionReport report = await Report("application\n  Permissions: [.Network, Permission.ReadFiles]\nfunction Main()\n  Http.Get(\"a\")\n");
        Assert.Equal(["Network", "ReadFiles"], report.Declared);
        Assert.Empty(report.Missing);
    }

    [Fact]
    public async Task A_permission_that_is_needed_but_not_declared_is_a_warning_at_the_call()
    {
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("application\n  Permissions: [.Network]\nfunction Main()\n  Process.Run([\"ls\"])\n");
        Diagnostic warning = Assert.Single(diagnostics);
        Assert.Equal("W0411", warning.Code);
        Assert.Equal(DiagnosticSeverity.Warning, warning.Severity);
        Assert.Equal(4, warning.Span.Line);
        Assert.Contains("Shell", warning.Message);
    }

    [Fact]
    public async Task Missing_lists_every_needed_permission_that_is_not_declared()
    {
        PermissionReport report = await Report("application\n  Permissions: [.Network]\nfunction Main()\n  Process.Run([\"ls\"])\n  FileSystem.WriteText(\"a\", \"b\")\n");
        Assert.Equal(["Shell", "WriteFiles"], report.Missing);
    }

    [Fact]
    public async Task An_empty_permission_list_declares_nothing()
        => Assert.Contains("W0411", await fixture.Codes("application\n  Permissions: []\nfunction Main()\n  Http.Get(\"a\")\n"));

    [Fact]
    public async Task A_shared_state_needs_read_access_and_writing_it_needs_write_access()
    {
        PermissionReport readOnly = await Report("state volume = 50 shared \"audio/volume\"\nderive doubled = volume * 2\n");
        Assert.Equal(["ReadStore"], readOnly.Required);
        PermissionReport written = await Report("state volume = 50 shared \"audio/volume\"\nfunction Louder()\n  volume += 1\n");
        Assert.Equal(["ReadStore", "WriteStore"], written.Required);
    }

    [Fact]
    public async Task Needs_in_imported_modules_count_toward_the_entry_files_permissions()
    {
        fixture.Source.Add("/app/Worker.ctrl", "function Work()\n  Process.Run([\"ls\"])\n");
        PermissionReport report = await Report("application\n  Permissions: [.RunScripts]\nimport \"Worker.ctrl\"\nfunction Main()\n  Work()\n");
        Assert.Equal(["Shell"], report.Missing);
        IReadOnlyList<Diagnostic> diagnostics = await fixture.Diagnostics("application\n  Permissions: [.RunScripts]\nimport \"Worker.ctrl\"\nfunction Main()\n  Work()\n");
        Assert.Equal("/app/Worker.ctrl", Assert.Single(diagnostics).Span.File);
    }

    [Fact]
    public async Task Only_the_entry_files_application_block_applies()
    {
        fixture.Source.Add("/app/Worker.ctrl", "application\n  Permissions: [.Shell]\n\nfunction Work()\n  Process.Run([\"ls\"])\n");
        PermissionReport report = await Report("import \"Worker.ctrl\"\nfunction Main()\n  Work()\n");
        Assert.Null(report.Declared);
    }

    [Fact]
    public async Task A_misspelled_permission_is_reported_with_the_nearest_member()
    {
        Diagnostic diagnostic = Assert.Single(await fixture.Diagnostics("application\n  Permissions: [.Shel]\n"));
        Assert.Equal("E0204", diagnostic.Code);
        Assert.Equal("Shell", Assert.Single(Assert.Single(diagnostic.Fixes).Edits).NewText);
    }

    [Fact]
    public async Task Accessibility_actions_need_control_input()
    {
        PermissionReport report = await Report("function Main(element: AccessibleElement)\n  element.Click()\n");
        Assert.Equal(["ControlInput"], report.Required);
    }

    [Fact]
    public async Task Option_to_leave_out_warnings_drops_the_permission_warning()
    {
        AnalysisResult result = await fixture.Tools.Analyzer.Analyze("/app/Main.ctrl", "application\n  Permissions: [.Network]\nfunction Main()\n  Process.Run([\"ls\"])\n", new AnalysisOptions { IncludeWarnings = false });
        Assert.Empty(result.Diagnostics);
        Assert.Equal(["Shell"], result.Permissions.Missing);
    }

    [Theory]
    [InlineData("Process.Run([\"a\"])", "Shell")]
    [InlineData("FileSystem.ReadText(\"a\")", "ReadFiles")]
    [InlineData("FileSystem.WriteText(\"a\", \"b\")", "WriteFiles")]
    [InlineData("Http.Get(\"a\")", "Network")]
    [InlineData("Desktop.TypeText(\"a\")", "ControlInput")]
    [InlineData("Environment.Get(\"HOME\")", "Environment")]
    [InlineData("Dbus.Call(\"a\")", "Dbus")]
    [InlineData("Runtime.Start(\"a.ctrl\")", "RunScripts")]
    [InlineData("System.Processes()", "ReadProcesses")]
    [InlineData("DataStore.Set(\"a\", 1)", "WriteStore")]
    public async Task Maps_calls_to_the_permission_they_need(string call, string permission)
    {
        PermissionReport report = await Report($"function Main()\n  {call}\n");
        Assert.Contains(permission, report.Required);
    }
}
