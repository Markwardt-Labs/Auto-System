namespace Markwardt.ControlScript.Tests;

public sealed class ScriptRecordAndEnumerationTests
{
    private readonly ScriptHarness harness = new();

    private readonly string declarations = "enumeration Page\n  Overview\n  Details\n  Settings\n\nenumeration Priority\n  Low = 1\n  Normal = 5\n  High = 10\n\nenumeration Tier\n  Free\n  Pro\n\nrecord TodoItem\n  Identifier: Integer key\n  Description: String\n  Done: Boolean = false\n  Tier: Tier = .Free\n  Token: String = Uuid.New()\n";

    [Theory]
    [InlineData("Page.Overview", "Page.Overview")]
    [InlineData("Page.Settings.Name", "\"Settings\"")]
    [InlineData("Page.Overview.Value", "0")]
    [InlineData("Page.Settings.Value", "2")]
    [InlineData("Priority.High.Value", "10")]
    [InlineData("ToString(Page.Details)", "\"Details\"")]
    [InlineData("\"{Page.Details}\"", "\"Details\"")]
    [InlineData("Page.Overview is Page", "true")]
    [InlineData("Page.Overview is Priority", "false")]
    [InlineData("Page.Overview == Page.Overview", "true")]
    [InlineData("Page.Overview == Page.Details", "false")]
    [InlineData("Page.Overview < Page.Settings", "true")]
    [InlineData("Page.Settings <= Page.Details", "false")]
    [InlineData("Page.Members()", "[Page.Overview, Page.Details, Page.Settings]")]
    [InlineData("Page.Members().Length", "3")]
    [InlineData("Page.Parse(\"Details\")", "Page.Details")]
    [InlineData("Page.Parse(\"details\")", "Page.Details")]
    [InlineData("Page.Parse(\"Nope\", Page.Overview)", "Page.Overview")]
    [InlineData("TypeOf(Page.Overview)", "\"Page\"")]
    public async Task EnumerationsBehaveAsTheSpecDescribes(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression, declarations));

    [Fact]
    public async Task ParsingAnUnknownNameIsAValueError()
        => Assert.Equal("ValueError", await harness.FailureKind("Page.Parse(\"Nope\")", declarations));

    [Fact]
    public async Task AnUnknownEnumerationMemberIsATypeErrorWithASuggestion()
    {
        ScriptException exception = await harness.Fails("Page.Overveiw", declarations);

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("Overview", exception.Message);
    }

    [Fact]
    public async Task EnumerationsOfDifferentTypesNeverCompareEqual()
        => Assert.Equal("false", await harness.Eval("Page.Overview == Tier.Free", declarations));

    [Fact]
    public async Task ComparingMembersOfDifferentEnumerationsWithOrderingIsATypeError()
        => Assert.Equal("TypeError", await harness.FailureKind("Page.Overview < Tier.Pro", declarations));

    [Fact]
    public async Task EnumerationMemberValuesCanBeFloatsAndStrings()
        => Assert.Equal("[1.5, \"a\"]", await harness.Eval("[Mixed.First.Value, Mixed.Second.Value]", "enumeration Mixed\n  First = 1.5\n  Second = \"a\""));

    [Fact]
    public async Task CommaSeparatedMembersAreAccepted()
        => Assert.Equal("3", await harness.Eval("Letters.Members().Length", "enumeration Letters\n  A, B, C"));

    [Theory]
    [InlineData("TodoItem(1, \"Buy milk\").Done", "false")]
    [InlineData("TodoItem(Identifier: 2, Description: \"x\", Done: true).Done", "true")]
    [InlineData("TodoItem(Description: \"x\", Identifier: 2).Identifier", "2")]
    [InlineData("TodoItem(1, \"x\", true).Done", "true")]
    [InlineData("TodoItem(1, \"x\").Tier", "Tier.Free")]
    [InlineData("TodoItem(1, \"x\") == TodoItem(1, \"x\")", "false")]
    [InlineData("TodoItem(1, \"x\", false, .Pro, \"t\") == TodoItem(1, \"x\", false, .Pro, \"t\")", "true")]
    [InlineData("TodoItem(1, \"x\") is TodoItem", "true")]
    [InlineData("TypeOf(TodoItem(1, \"x\"))", "\"TodoItem\"")]
    [InlineData("TodoItem.Fields()", "[\"Identifier\", \"Description\", \"Done\", \"Tier\", \"Token\"]")]
    public async Task RecordsAreConstructedPositionallyOrByName(string expression, string expected)
        => Assert.Equal(expected, await harness.Eval(expression, declarations));

    [Fact]
    public async Task FieldDefaultsAreEvaluatedAgainForEveryRecord()
        => Assert.Equal("true", await harness.Eval("TodoItem(1, \"a\").Token != TodoItem(2, \"b\").Token", declarations));

    [Fact]
    public async Task DefaultsCanReferToTheModuleScope()
        => Assert.Equal("5", await harness.Eval("Box().Size", "let base = 5\nrecord Box\n  Size: Integer = base"));

    [Fact]
    public async Task MissingUnknownAndMistypedFieldsAreErrors()
    {
        Assert.Equal("ValueError", await harness.FailureKind("TodoItem(1)", declarations));
        Assert.Equal("ValueError", await harness.FailureKind("TodoItem(1, \"x\", Bogus: 1)", declarations));
        Assert.Equal("TypeError", await harness.FailureKind("TodoItem(\"one\", \"x\")", declarations));
        Assert.Equal("ValueError", await harness.FailureKind("TodoItem(1, \"x\", true, .Free, \"t\", 99)", declarations));
    }

    [Fact]
    public async Task AnUnknownFieldIsReportedWithTheNearestName()
    {
        ScriptException exception = await harness.Fails("TodoItem(Identifier: 1, Descripton: \"x\")", declarations);

        Assert.Contains("Description", exception.Message);
    }

    [Fact]
    public async Task ReadingAnUnknownFieldIsATypeErrorWithASuggestion()
    {
        ScriptException exception = await harness.Fails("TodoItem(1, \"x\").Descripton", declarations);

        Assert.Equal("TypeError", exception.Error.Kind.Name);
        Assert.Contains("Description", exception.Message);
    }

    [Fact]
    public async Task AssignedFieldsAreCheckedAgainstTheirAnnotation()
    {
        Assert.Equal("TypeError", await harness.FailureKind("let item = TodoItem(1, \"x\")\nitem.Done = \"yes\"", declarations));
        Assert.Equal("true", await harness.Eval("let item = TodoItem(1, \"x\")\nitem.Done = true\nitem.Done", declarations));
    }

    [Fact]
    public async Task RecordsHaveReferenceSemantics()
        => Assert.Equal("true", await harness.Eval("let a = TodoItem(1, \"x\")\nlet b = a\nb.Done = true\na.Done", declarations));

    [Fact]
    public async Task WithMakesAChangedCopy()
        => Assert.Equal("[\"Buy oat milk\", false, \"Buy milk\"]", await harness.Eval("let item = TodoItem(1, \"Buy milk\")\nlet copy = item.With(Description: \"Buy oat milk\")\n[copy.Description, copy.Done, item.Description]", declarations));

    [Fact]
    public async Task WithResolvesEnumerationShorthandsAgainstTheFieldTypes()
        => Assert.Equal("Tier.Pro", await harness.Eval("TodoItem(1, \"x\").With(Tier: .Pro).Tier", declarations));

    [Fact]
    public async Task RecordsConvertToMapsAndBack()
    {
        Assert.Equal("[\"Identifier\", \"Description\"]", await harness.Eval("TodoItem(1, \"x\").ToMap().Keys().Take(2)", declarations));
        Assert.Equal("\"x\"", await harness.Eval("TodoItem.FromMap(Map(identifier: 3, description: \"x\")).Description", declarations));
    }

    [Fact]
    public async Task ToMapAppliesKeyStyleShorthands()
        => Assert.Equal("[\"identifier\", \"description\"]", await harness.Eval("TodoItem(1, \"x\").ToMap(keyStyle: .LowerCamelCase).Keys().Take(2)", declarations));

    [Fact]
    public async Task RecordFieldsDeclareKeysAndFormerNames()
    {
        IScriptProgram program = await harness.LoadText("record Contact\n  Id: Integer key\n  Handle: String? = null formerly Alias\n");

        RecordType type = program.Entry.FindDefinition<RecordDefinition>("Contact")!.Type;

        Assert.Equal("Id", type.KeyField!.Name);
        Assert.Equal(["Alias"], type.Fields[1].FormerlyNames);
        Assert.Equal("grace", type.FromMap(MapValue.Of([new("id", new IntegerValue(1)), new("alias", new StringValue("grace"))])).Get("Handle").ToText());
    }

    [Fact]
    public async Task RecordsMayReferToRecordsDeclaredLater()
        => Assert.Equal("\"deep\"", await harness.Eval("Outer(Inner(\"deep\")).Child.Name", "record Outer\n  Child: Inner\nrecord Inner\n  Name: String"));

    [Fact]
    public async Task RecordFieldAnnotationsAcceptOnlyMatchingRecords()
        => Assert.Equal("TypeError", await harness.FailureKind("Outer(Other(\"x\"))", "record Outer\n  Child: Inner\nrecord Inner\n  Name: String\nrecord Other\n  Name: String"));

    [Fact]
    public async Task ARecordMayHaveListsOfRecordsAsFields()
        => Assert.Equal("2", await harness.Eval("Group([Member(\"a\"), Member(\"b\")]).Members.Length", "record Member\n  Name: String\nrecord Group\n  Members: List<Member>"));

    [Fact]
    public async Task BuiltInRecordsCanBeConstructedAndMatched()
        => Assert.Equal("\"M\"", await harness.Eval("let m = RegularExpressionMatch(\"M\", 0, [], Map())\nmatch m\n  RegularExpressionMatch(Text: text) => text"));

    [Fact]
    public async Task RecordsAreImportedWithTheirTypeAndDefinition()
    {
        IScriptProgram program = await harness.LoadText(declarations);

        RecordDefinition definition = program.Entry.FindDefinition<RecordDefinition>("TodoItem")!;
        EnumerationDefinition page = program.Entry.FindDefinition<EnumerationDefinition>("Page")!;

        Assert.Equal("TodoItem", definition.Type.Name);
        Assert.Equal(["Overview", "Details", "Settings"], page.Type.Members.Select(member => member.Name));
        Assert.Equal(declarations.Length > 0, program.Definitions.Count >= 4);
    }
}
