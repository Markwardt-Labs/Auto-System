namespace Markwardt.ControlScript.Tests;

public sealed class EntityTreeTests
{
    private readonly ParserFixture fixture = new();

    [Fact]
    public void WindowHasParametersHiddenFlagAndNodeBody()
    {
        WindowSyntax window = Assert.IsType<WindowSyntax>(Assert.Single(fixture.ParseModule("window Editor(filePath: String) hidden\n  Title: \"Editing {filePath}\"\n  Column\n    Text \"x\"\n")));

        Assert.Equal("Editor", window.Name);
        Assert.True(window.IsHidden);
        Assert.Equal("filePath", Assert.Single(window.Parameters).Name);
        Assert.IsType<PropertyItemSyntax>(window.Items[0]);
        Assert.IsType<NodeElementSyntax>(window.Items[1]);
    }

    [Fact]
    public void WindowWithoutBodyIsAllowed()
        => Assert.Empty(Assert.IsType<WindowSyntax>(Assert.Single(fixture.ParseModule("window Main\n"))).Items);

    [Fact]
    public void ComponentHasParametersAndSlot()
    {
        ComponentSyntax component = Assert.IsType<ComponentSyntax>(Assert.Single(fixture.ParseModule("component Card(title: String, subtitle = null)\n  Column\n    slot\n")));

        Assert.Equal(["title", "subtitle"], component.Parameters.Select(parameter => parameter.Name));
        NodeElementSyntax column = Assert.IsType<NodeElementSyntax>(Assert.Single(component.Items));
        Assert.IsType<SlotSyntax>(Assert.Single(column.Items));
    }

    [Fact]
    public void EnumerationMembersMayHaveValues()
    {
        EnumerationSyntax enumeration = Assert.IsType<EnumerationSyntax>(Assert.Single(fixture.ParseModule("enumeration Priority\n  Low = 1\n  Normal = -5, High = \"x\"\n  Other\n")));

        Assert.Equal(["Low", "Normal", "High", "Other"], enumeration.Members.Select(member => member.Name));
        Assert.Equal(1, Assert.IsType<IntegerLiteralSyntax>(enumeration.Members[0].Value).Value);
        Assert.Equal(-5, Assert.IsType<IntegerLiteralSyntax>(enumeration.Members[1].Value).Value);
        Assert.IsType<StringLiteralSyntax>(enumeration.Members[2].Value);
        Assert.Null(enumeration.Members[3].Value);
    }

    [Fact]
    public void RecordFieldsHaveKeyDefaultAndFormerName()
    {
        RecordSyntax record = Assert.IsType<RecordSyntax>(Assert.Single(fixture.ParseModule("record TodoItem\n  Identifier: Integer key\n  Description: String\n  Done: Boolean = false\n  DueDate: Integer? = null formerly Due\n")));

        Assert.True(record.Fields[0].IsKey);
        Assert.Null(record.Fields[1].Default);
        Assert.IsType<BooleanLiteralSyntax>(record.Fields[2].Default);
        Assert.Equal("Due", record.Fields[3].FormerName);
        Assert.True(Assert.IsType<NamedTypeSyntax>(record.Fields[3].Type).IsNullable);
    }

    [Fact]
    public void StyleHoldsPropertiesAndStateBlocks()
    {
        StyleSyntax style = Assert.IsType<StyleSyntax>(Assert.Single(fixture.ParseModule("style Primary\n  Background: Theme.Accent\n  Hover\n    Opacity: 0.9\n")));

        Assert.IsType<PropertyItemSyntax>(style.Items[0]);
        StateBlockSyntax hover = Assert.IsType<StateBlockSyntax>(style.Items[1]);
        Assert.Equal(VisualState.Hover, hover.State);
        Assert.Equal("Opacity", Assert.Single(hover.Properties).Name);
    }

    [Fact]
    public void StyleFormsRecordTheirNameAndWidget()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule(
            "style Primary\n  A: 1\nstyle Danger for Button\n  A: 1\nstyle for Button\n  A: 1\nprivate style for Window\n  A: 1\nstyle Button\n  A: 1\n");

        StyleSyntax named = Assert.IsType<StyleSyntax>(statements[0]);
        StyleSyntax namedForWidget = Assert.IsType<StyleSyntax>(statements[1]);
        StyleSyntax anonymous = Assert.IsType<StyleSyntax>(statements[2]);
        StyleSyntax privateAnonymous = Assert.IsType<StyleSyntax>(statements[3]);
        StyleSyntax widgetNamed = Assert.IsType<StyleSyntax>(statements[4]);
        Assert.Equal(("Primary", null), (named.Name, named.ForWidget));
        Assert.Equal(("Danger", "Button"), (namedForWidget.Name, namedForWidget.ForWidget));
        Assert.Equal((null, "Button"), (anonymous.Name, anonymous.ForWidget));
        Assert.True(privateAnonymous.IsPrivate);
        Assert.Equal("Window", privateAnonymous.ForWidget);
        Assert.Equal(("Button", null), (widgetNamed.Name, widgetNamed.ForWidget));
    }

    [Fact]
    public void StylePartBlocksHoldPropertiesAndStateBlocks()
    {
        StyleSyntax style = Assert.IsType<StyleSyntax>(Assert.Single(fixture.ParseModule(
            "style Fancy for Slider\n  Height: 4\n  Track\n    Height: 4\n  Thumb\n    Width: 16\n    Hover\n      Background: Theme.Accent\n  Pressed\n    Opacity: 1\n")));

        Assert.IsType<PropertyItemSyntax>(style.Items[0]);
        PartBlockSyntax track = Assert.IsType<PartBlockSyntax>(style.Items[1]);
        PartBlockSyntax thumb = Assert.IsType<PartBlockSyntax>(style.Items[2]);
        Assert.Equal("Track", track.Name);
        Assert.Equal("Height", Assert.IsType<PropertyItemSyntax>(Assert.Single(track.Items)).Name);
        Assert.Equal("Thumb", thumb.Name);
        Assert.IsType<PropertyItemSyntax>(thumb.Items[0]);
        Assert.Equal(VisualState.Hover, Assert.IsType<StateBlockSyntax>(thumb.Items[1]).State);
        Assert.Equal(VisualState.Pressed, Assert.IsType<StateBlockSyntax>(style.Items[3]).State);
    }

    [Fact]
    public void ThemeHoldsPropertiesAndStyles()
    {
        ThemeSyntax theme = Assert.IsType<ThemeSyntax>(Assert.Single(fixture.ParseModule(
            "theme Ocean extends Dark\n  Accent: #06b6d4\n  Fonts: [\"~/Fonts/Inter.ttf\"]\n\n  style for Button\n    CornerRadius: 999\n  style Wide for Button\n    Track\n      A: 1\n  Brand: #7c3aed\n")));

        Assert.Equal(["Accent", "Fonts", "Brand"], theme.Properties.Select(property => property.Name));
        Assert.Equal(2, theme.Styles.Count);
        Assert.Equal((null, "Button"), (theme.Styles[0].Name, theme.Styles[0].ForWidget));
        Assert.Equal(("Wide", "Button"), (theme.Styles[1].Name, theme.Styles[1].ForWidget));
        Assert.IsType<PartBlockSyntax>(Assert.Single(theme.Styles[1].Items));
    }

    [Fact]
    public void StyleInsideAWindowBodyIsANodeItem()
    {
        WindowSyntax window = Assert.IsType<WindowSyntax>(Assert.Single(fixture.ParseModule("window W\n  style for Button\n    A: 1\n  Button \"x\"\n")));

        StyleSyntax style = Assert.IsType<StyleSyntax>(Assert.IsType<NodeStatementSyntax>(window.Items[0]).Statement);
        Assert.Equal("Button", style.ForWidget);
        Assert.IsType<NodeElementSyntax>(window.Items[1]);
    }

    [Fact]
    public void ThemeMayExtendAnother()
    {
        ThemeSyntax theme = Assert.IsType<ThemeSyntax>(Assert.Single(fixture.ParseModule("theme Ocean extends Dark\n  Accent: #06b6d4\n")));

        Assert.Equal("Dark", theme.Extends);
        Assert.Single(theme.Properties);
    }

    [Fact]
    public void TimersAndServicesCarryTheirClauses()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule("timer Tick every 1Second => now = Time.Now()\ntimer Reminder after 5Minutes paused\n  Notify()\nservice Watcher restart 2Seconds\n  Go()\nservice Plain\n  Go()\nservice Bare restart\n  Go()\n");

        TimerSyntax tick = Assert.IsType<TimerSyntax>(statements[0]);
        TimerSyntax reminder = Assert.IsType<TimerSyntax>(statements[1]);
        ServiceSyntax watcher = Assert.IsType<ServiceSyntax>(statements[2]);
        ServiceSyntax plain = Assert.IsType<ServiceSyntax>(statements[3]);
        ServiceSyntax bare = Assert.IsType<ServiceSyntax>(statements[4]);
        Assert.Equal((TimerMode.Every, true, false), (tick.Mode, tick.Body.IsInline, tick.IsPaused));
        Assert.Equal((TimerMode.After, true), (reminder.Mode, reminder.IsPaused));
        Assert.True(watcher.HasRestart);
        Assert.NotNull(watcher.RestartDelay);
        Assert.False(plain.HasRestart);
        Assert.True(bare.HasRestart);
        Assert.Null(bare.RestartDelay);
    }

    [Fact]
    public void TrayTestApplicationAndHandlersParse()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule("application\n  Name: \"Disk Usage\"\ntray Status\n  Icon: \"x\"\n  MenuItem \"Quit\"\n    on Click => Exit()\ntest Adding\n  Add()\non Start\n  Refresh()\non Message(value) => Handle(value)\n");

        Assert.Equal("Name", Assert.Single(Assert.IsType<ApplicationSyntax>(statements[0]).Properties).Name);
        Assert.Equal(2, Assert.IsType<TraySyntax>(statements[1]).Items.Count);
        Assert.Equal("Adding", Assert.IsType<TestSyntax>(statements[2]).Name);
        Assert.Equal("Start", Assert.IsType<HandlerSyntax>(statements[3]).EventName);
        HandlerSyntax message = Assert.IsType<HandlerSyntax>(statements[4]);
        Assert.Equal("value", Assert.Single(message.Parameters).Name);
        Assert.True(message.Body.IsInline);
    }

    [Fact]
    public void ContextualWordsAreIdentifiersWhereNoNameFollows()
    {
        ExpressionStatementSyntax statement = Assert.IsType<ExpressionStatementSyntax>(Assert.Single(fixture.ParseModule("window\n")));
        AssignmentSyntax assignment = Assert.IsType<AssignmentSyntax>(Assert.Single(fixture.ParseModule("record = 3\n")));

        Assert.IsType<NameExpressionSyntax>(statement.Expression);
        Assert.Equal("record", Assert.IsType<NameExpressionSyntax>(assignment.Target).Name);
    }

    [Fact]
    public void PrivateAppliesToDeclarationsAndEntities()
    {
        IReadOnlyList<StatementSyntax> statements = fixture.ParseModule("private window W\nprivate record R\n  A: Integer\nprivate constant c = 1\n");

        Assert.True(Assert.IsType<WindowSyntax>(statements[0]).IsPrivate);
        Assert.True(Assert.IsType<RecordSyntax>(statements[1]).IsPrivate);
        Assert.True(Assert.IsType<VariableDeclarationSyntax>(statements[2]).IsPrivate);
    }

    [Fact]
    public void EntityDocumentationIsAttached()
    {
        WindowSyntax window = Assert.IsType<WindowSyntax>(Assert.Single(fixture.ParseModule("/// The main window.\nwindow Main\n")));

        Assert.Equal("The main window.", window.Documentation);
    }

    [Fact]
    public void TwoKeyFieldsAreReportedWithTheirCode()
    {
        ParseResult result = fixture.Parse("record R\n  A: Integer key\n  B: String key\n");

        Assert.Equal("E0419", Assert.Single(result.Diagnostics).Code);
    }
}
