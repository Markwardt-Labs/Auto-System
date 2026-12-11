namespace Markwardt.ControlScript.Tests;

public sealed class CatalogTests
{
    private readonly ILibraryCatalog library = new LibraryCatalog();
    private readonly IWidgetCatalog widgets = new WidgetCatalog();

    [Theory]
    [InlineData("let", true)]
    [InlineData("from", true)]
    [InlineData("on", true)]
    [InlineData("null", true)]
    [InlineData("window", false)]
    [InlineData("source", false)]
    public void Knows_the_reserved_words(string word, bool reserved)
        => Assert.Equal(reserved, library.IsReserved(word));

    [Theory]
    [InlineData("Process.Run", "Shell")]
    [InlineData("Process.Output", "Shell")]
    [InlineData("FileSystem.ReadText", "ReadFiles")]
    [InlineData("FileSystem.Remove", "WriteFiles")]
    [InlineData("Json.ReadFile", "ReadFiles")]
    [InlineData("Json.WriteFile", "WriteFiles")]
    [InlineData("Http.Get", "Network")]
    [InlineData("Environment.Get", "Environment")]
    [InlineData("Dbus.Call", "Dbus")]
    [InlineData("Desktop.Windows", "ReadWindows")]
    [InlineData("Desktop.FocusWindow", "ControlWindows")]
    [InlineData("Desktop.SendKey", "ControlInput")]
    [InlineData("Desktop.Screenshot", "CaptureScreen")]
    [InlineData("DataStore.Get", "ReadStore")]
    [InlineData("DataStore.Set", "WriteStore")]
    [InlineData("System.PowerOff", "Power")]
    public void Maps_functions_to_permissions(string function, string permission)
        => Assert.Contains(permission, library.PermissionsFor(function));

    [Theory]
    [InlineData("Math.Floor")]
    [InlineData("Format.Bytes")]
    [InlineData("Process.FindExecutable")]
    [InlineData("Log.Information")]
    public void Functions_that_need_nothing_map_to_no_permission(string function)
        => Assert.Empty(library.PermissionsFor(function));

    [Fact]
    public void A_function_that_needs_two_permissions_lists_both()
        => Assert.Equal(["Network", "WriteFiles"], library.PermissionsFor("Http.Download"));

    [Theory]
    [InlineData("Process.Run", true)]
    [InlineData("Process.Start", false)]
    [InlineData("FileSystem.ReadText", true)]
    [InlineData("Time.Sleep", true)]
    [InlineData("Time.Now", false)]
    [InlineData("Math.Floor", false)]
    [InlineData("Http.Get", true)]
    [InlineData("Desktop.Notify", false)]
    [InlineData("Console.ReadLine", true)]
    [InlineData("Automation.WaitUntil", true)]
    [InlineData("Task.Start", false)]
    public void Knows_which_functions_suspend(string function, bool suspends)
        => Assert.Equal(suspends, library.Suspends(function));

    [Theory]
    [InlineData("Http.Get", true)]
    [InlineData("Process.Output", true)]
    [InlineData("FileSystem.ReadText", true)]
    [InlineData("Math.Floor", false)]
    public void Knows_which_functions_return_untrusted_text(string function, bool untrusted)
        => Assert.Equal(untrusted, library.ReturnsUntrusted(function));

    [Theory]
    [InlineData("DiskInformation", "Mount")]
    [InlineData("DirectoryEntry", "Path")]
    [InlineData("DesktopWindow", "Identifier")]
    [InlineData("ProcessInformation", "ProcessId")]
    public void Knows_the_keys_of_built_in_records(string record, string key)
        => Assert.Equal(key, library.BuiltinKey(record));

    [Fact]
    public void Other_records_have_no_built_in_key()
        => Assert.Null(library.BuiltinKey("HttpResponse"));

    [Fact]
    public void Primitive_types_resolve_to_static_types()
    {
        Assert.Equal("Integer", library.Primitive("Integer")!.Describe());
        Assert.Equal("List", library.Primitive("List")!.Describe());
        Assert.Null(library.Primitive("Widget"));
        Assert.False(library.Primitive("Any")!.IsKnown);
    }

    [Fact]
    public void Knows_namespaces_types_and_globals()
    {
        Assert.True(library.IsNamespace("FileSystem"));
        Assert.False(library.IsNamespace("Nothing"));
        Assert.True(library.IsType("ProcessResult"));
        Assert.True(library.IsGlobal("Print"));
        Assert.True(library.IsGlobal("arguments"));
    }

    [Fact]
    public void Lists_the_members_of_library_enumerations()
    {
        Assert.Contains("ReadStore", library.EnumerationMembers("Permission")!);
        Assert.Equal(["Minimize", "Maximize", "Close"], library.EnumerationMembers("WindowButton"));
        Assert.Null(library.EnumerationMembers("Nothing"));
    }

    [Fact]
    public void Widgets_have_primary_arguments_properties_and_events()
    {
        WidgetInfo button = widgets.Find("Button")!;
        Assert.Equal("Label", button.Primary);
        Assert.Equal("Click", button.DefaultEvent);
        Assert.Equal("ButtonVariant", widgets.PropertyType(button, "Variant"));
        Assert.Contains("Click", widgets.EventNames(button));
        Assert.Null(widgets.Find("Nothing"));
    }

    [Fact]
    public void Widgets_inherit_common_and_style_properties()
    {
        WidgetInfo text = widgets.Find("Text")!;
        Assert.Equal("Condition", widgets.PropertyType(text, "Visible"));
        Assert.Equal("Alignment", widgets.PropertyType(text, "Align"));
        Assert.Null(widgets.PropertyType(text, "Colour"));
        Assert.Contains("Padding", widgets.PropertyNames(null));
    }

    [Fact]
    public void Windows_accept_text_properties_for_their_content()
    {
        Assert.Contains("FontSize", widgets.WindowProperties.Keys);
        Assert.Contains("Title", widgets.WindowProperties.Keys);
        Assert.Contains("Close", widgets.WindowEvents);
    }

    [Fact]
    public void Knows_the_instance_events_and_application_properties()
    {
        Assert.Equal(["Prepare", "Start", "Stop", "Message", "Reload", "Error"], widgets.InstanceEvents);
        Assert.Contains("Permissions", widgets.ApplicationProperties.Keys);
        Assert.Contains("StorePaths", widgets.ApplicationProperties.Keys);
        Assert.Equal(["Click", "RightClick", "Scroll"], widgets.TrayEvents);
    }

    [Fact]
    public void Every_widget_with_a_default_event_has_that_event()
    {
        foreach (string name in widgets.Names)
        {
            WidgetInfo widget = widgets.Find(name)!;
            if (widget.DefaultEvent is not null)
            {
                Assert.Contains(widget.DefaultEvent, widgets.EventNames(widget));
            }
        }
    }

    [Fact]
    public void Protects_built_in_names_but_not_ordinary_ones()
    {
        ToolingFixture fixture = new();
        IProtectedNames names = new ProtectedNameCatalog(fixture.Registry, widgets);
        Assert.True(names.Contains("Math"));
        Assert.True(names.Contains("Text"));
        Assert.True(names.Contains("Print"));
        Assert.True(names.Contains("Integer"));
        Assert.False(names.Contains("Item"));
        Assert.False(names.Contains("TodoItem"));
        Assert.Contains("FileSystem", names.TypeNames);
    }
}
