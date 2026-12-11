namespace Markwardt.ControlScript.Tests;

public sealed class PlatformWindowOptionsFactoryTests
{
    public PlatformWindowOptionsFactoryTests()
    {
        window.SetupGet(mock => mock.Values).Returns(values);
        window.SetupGet(mock => mock.Title).Returns("Title");
        window.SetupGet(mock => mock.Definition).Returns(new WindowDefinition
        {
            Name = "MainWindow",
            ModulePath = "/app/scripts/Main.ctrl",
            Scope = new Mock<IScriptScope>().Object,
            Span = default,
            Syntax = new WindowSyntax { Span = default, Name = "MainWindow", Parameters = [], Items = [] },
        });
    }

    private readonly Mock<IWindowInstance> window = new();
    private readonly ConcurrentDictionary<string, ScriptValue> values = new();

    [Fact]
    public void DefaultsMatchTheDocumentedWindowDefaults()
    {
        PlatformWindowOptions options = new PlatformWindowOptionsFactory().Create(window.Object, null);

        Assert.Equal("Title", options.Title);
        Assert.Equal(640, options.Width);
        Assert.Equal(480, options.Height);
        Assert.True(options.Resizable);
        Assert.True(options.Decorated);
        Assert.False(options.Transparent);
        Assert.False(options.AlwaysOnTop);
        Assert.False(options.FullScreen);
        Assert.Equal(WindowKind.Normal, options.Kind);
        Assert.Null(options.IconPath);
        Assert.Null(options.MinimumWidth);
        Assert.Null(options.MaximumHeight);
    }

    [Fact]
    public void ValuesAreTakenFromTheWindowProperties()
    {
        values["Width"] = new IntegerValue(300);
        values["Height"] = new NumberValue(200.7);
        values["MinimumWidth"] = new IntegerValue(100);
        values["MinimumHeight"] = new IntegerValue(50);
        values["MaximumWidth"] = new IntegerValue(900);
        values["MaximumHeight"] = new IntegerValue(800);
        values["Resizable"] = ConditionValue.False;
        values["Transparent"] = ConditionValue.True;
        values["AlwaysOnTop"] = ConditionValue.True;
        values["FullScreen"] = ConditionValue.True;

        PlatformWindowOptions options = new PlatformWindowOptionsFactory().Create(window.Object, null);

        Assert.Equal(300, options.Width);
        Assert.Equal(200, options.Height);
        Assert.Equal(100, options.MinimumWidth);
        Assert.Equal(50, options.MinimumHeight);
        Assert.Equal(900, options.MaximumWidth);
        Assert.Equal(800, options.MaximumHeight);
        Assert.False(options.Resizable);
        Assert.True(options.Transparent);
        Assert.True(options.AlwaysOnTop);
        Assert.True(options.FullScreen);
    }

    [Theory]
    [InlineData("Normal", "Normal")]
    [InlineData("Dialog", "Dialog")]
    [InlineData("Popup", "Popup")]
    [InlineData("Tool", "Tool")]
    public void KindIsTheWindowKindMember(string member, string expected)
    {
        values["Kind"] = BuiltinEnumerations.Find("WindowKind")!.Member(member);

        Assert.Equal(expected, new PlatformWindowOptionsFactory().Create(window.Object, null).Kind.ToString());
    }

    [Fact]
    public void PopupsAreAlwaysBorderless()
    {
        values["Kind"] = BuiltinEnumerations.Find("WindowKind")!.Member("Popup");
        values["Decorated"] = ConditionValue.True;

        Assert.False(new PlatformWindowOptionsFactory().Create(window.Object, null).Decorated);
    }

    [Fact]
    public void DecoratedFalseGivesABorderlessWindow()
    {
        values["Decorated"] = ConditionValue.False;

        Assert.False(new PlatformWindowOptionsFactory().Create(window.Object, null).Decorated);
    }

    [Fact]
    public void ParentIsPassedThrough()
    {
        IPlatformWindow parent = new Mock<IPlatformWindow>().Object;

        Assert.Same(parent, new PlatformWindowOptionsFactory().Create(window.Object, parent).Parent);
    }

    [Fact]
    public void IconPathsResolveAgainstTheModuleDirectory()
    {
        values["Icon"] = new TextValue("icons/app.png");

        Assert.Equal("/app/scripts/icons/app.png", new PlatformWindowOptionsFactory().Create(window.Object, null).IconPath);
    }

    [Fact]
    public void AbsoluteIconPathsAreKept()
    {
        values["Icon"] = new TextValue("/usr/share/icon.png");

        Assert.Equal("/usr/share/icon.png", new PlatformWindowOptionsFactory().Create(window.Object, null).IconPath);
    }

    [Fact]
    public void AlwaysOnTopAndFullScreenAreIgnoredWhileAnApprovalIsPending()
    {
        values["AlwaysOnTop"] = ConditionValue.True;
        values["FullScreen"] = ConditionValue.True;
        PlatformWindowOptionsFactory factory = new(() => true);

        PlatformWindowOptions options = factory.Create(window.Object, null);

        Assert.True(factory.IsApprovalPending);
        Assert.False(options.AlwaysOnTop);
        Assert.False(options.FullScreen);
    }

    [Fact]
    public void ApprovalStateIsReadEachTime()
    {
        bool pending = false;
        PlatformWindowOptionsFactory factory = new(() => pending);
        values["AlwaysOnTop"] = ConditionValue.True;

        Assert.True(factory.Create(window.Object, null).AlwaysOnTop);
        pending = true;
        Assert.False(factory.Create(window.Object, null).AlwaysOnTop);
    }

    [Fact]
    public void WithoutAnApprovalFunctionNothingIsPending()
        => Assert.False(new PlatformWindowOptionsFactory().IsApprovalPending);

    [Fact]
    public void WrongTypedValuesFallBackToTheDefaults()
    {
        values["Width"] = new TextValue("wide");
        values["Resizable"] = new TextValue("yes");

        PlatformWindowOptions options = new PlatformWindowOptionsFactory().Create(window.Object, null);

        Assert.Equal(640, options.Width);
        Assert.True(options.Resizable);
    }
}
