namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class RecordTests
{
    private readonly EnumerationType priority = new("Priority", [new("Low", null), new("High", null)]);
    private int counter;

    private RecordType Todo()
        => new("TodoItem",
        [
            new RecordField { Name = "Identifier", Type = ScriptType.FromName("Integer")!, IsKey = true },
            new RecordField { Name = "Description", Type = ScriptType.FromName("Text")! },
            new RecordField { Name = "Done", Type = ScriptType.FromName("Condition")!, Default = () => V.B(false) },
            new RecordField { Name = "DueDate", Type = ScriptType.NullableOf(ScriptType.FromName("Integer")!), Default = () => V.Null, FormerlyNames = ["Due"] },
            new RecordField { Name = "Priority", Type = ScriptType.ForEnumeration(priority), Default = () => priority.Member("Low") },
        ]);

    [Fact]
    public void FieldsAreReadAndAssignedAsSlotsWithTheTypeChecked()
    {
        RecordType type = new("Box", [new RecordField { Name = "Count", Type = ScriptType.FromName("Number")! }, new RecordField { Name = "On", Type = ScriptType.FromName("Condition")! }]);
        RecordValue box = type.Create([Slot.FromInteger(2), Slot.FromCondition(true)]);

        Assert.True(box.GetSlotAt(0).IsNumber);
        Assert.Equal(2.0, box.GetSlotAt(0).Number);
        Assert.True(box.GetSlotAt(1).Condition);

        box.SetSlotAt(1, Slot.FromCondition(false));
        ScriptException error = Assert.Throws<ScriptException>(() => box.SetSlotAt(1, Slot.FromInteger(1)));

        Assert.False(box.GetSlotAt(1).Condition);
        Assert.Contains("Field On of Box", error.Message);
        Assert.Equal(box, type.Create([Slot.FromNumber(2), Slot.FromCondition(false)]));
    }

    [Fact]
    public void ConstructionWithNamedAndDefaultedFields()
    {
        RecordValue item = Todo().Create([], [new("Identifier", V.I(1)), new("Description", V.S("Buy milk"))]);
        V.Eq(V.B(false), item.Get("Done"));
        V.Eq(V.Null, item.Get("DueDate"));
        V.Eq(priority.Member("Low"), item.Get("Priority"));
        Assert.Equal("TodoItem", item.TypeName);
    }

    [Fact]
    public void ConstructionPositionalInDeclarationOrder()
    {
        RecordValue item = Todo().Create([V.I(1), V.S("x"), V.B(true)], []);
        V.Eq(V.B(true), item.Get("Done"));
    }

    [Fact]
    public void DefaultsAreEvaluatedForEveryInstance()
    {
        RecordType type = new("Thing", [new RecordField { Name = "Id", Type = ScriptType.FromName("Integer")!, Default = () => V.I(++counter) }]);
        V.Eq(V.I(1), type.Create([], []).Get("Id"));
        V.Eq(V.I(2), type.Create([], []).Get("Id"));
    }

    [Fact]
    public void MissingUnknownAndRepeatedFieldsAreValueErrors()
    {
        RecordType type = Todo();
        V.Throws("ValueError", () => type.Create([], [new("Identifier", V.I(1))]));
        ScriptException unknown = V.Throws("ValueError", () => type.Create([], [new("Identifier", V.I(1)), new("Description", V.S("x")), new("Dne", V.Null)]));
        Assert.Contains("Done", unknown.Message, StringComparison.Ordinal);
        V.Throws("ValueError", () => type.Create([V.I(1)], [new("Identifier", V.I(2)), new("Description", V.S("x"))]));
        V.Throws("ValueError", () => type.Create([V.I(1), V.S("x"), V.B(false), V.Null, priority.Member("Low"), V.I(1)], []));
    }

    [Fact]
    public void MistypedFieldsAreTypeErrors()
    {
        RecordType type = Todo();
        ScriptException exception = V.Throws("TypeError", () => type.Create([], [new("Identifier", V.S("1")), new("Description", V.S("x"))]));
        Assert.Contains("Identifier", exception.Message, StringComparison.Ordinal);
        V.Throws("TypeError", () => type.Create([], [new("Identifier", V.I(1)), new("Description", V.S("x")), new("Priority", V.S("Low"))]));
    }

    [Fact]
    public void IntegerIsAcceptedForFloatFields()
    {
        RecordType type = new("Box", [new RecordField { Name = "Width", Type = ScriptType.FromName("Number")! }]);
        ScriptValue width = type.Create([V.I(3)], []).Get("Width");
        Assert.IsType<NumberValue>(width);
    }

    [Fact]
    public void RecordsAreMutableWithCheckedAssignment()
    {
        RecordValue item = Todo().Create([V.I(1), V.S("x")], []);
        int changes = 0;
        item.Changed += _ => changes++;
        item.Set("Done", V.B(true));
        V.Eq(V.B(true), item.Get("Done"));
        Assert.Equal(1, changes);
        V.Throws("TypeError", () => item.Set("Done", V.I(1)));
        V.Throws("TypeError", () => item.Set("Nope", V.I(1)));
    }

    [Fact]
    public void EqualityIsStructuralAndCopiesAreIndependent()
    {
        RecordType type = Todo();
        RecordValue first = type.Create([V.I(1), V.S("x")], []);
        RecordValue second = type.Create([V.I(1), V.S("x")], []);
        V.Eq(first, second);
        second.Set("Done", V.B(true));
        V.Ne(first, second);
        RecordValue clone = first.Clone();
        clone.Set("Description", V.S("y"));
        V.Eq(V.S("x"), first.Get("Description"));
        Assert.NotEqual(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void RecordsOfDifferentTypesAreUnequal()
    {
        RecordType one = new("One", [new RecordField { Name = "A", Type = ScriptType.Any }]);
        RecordType two = new("Two", [new RecordField { Name = "A", Type = ScriptType.Any }]);
        V.Ne(one.Create([V.I(1)], []), two.Create([V.I(1)], []));
    }

    [Fact]
    public void WithCopiesWithChanges()
    {
        RecordValue item = Todo().Create([V.I(1), V.S("Buy milk")], []);
        RecordValue renamed = item.With([new("Description", V.S("Buy oat milk"))]);
        V.Eq(V.S("Buy milk"), item.Get("Description"));
        V.Eq(V.S("Buy oat milk"), renamed.Get("Description"));
        V.Throws("TypeError", () => item.With([new("Done", V.I(1))]));
    }

    [Fact]
    public async Task WithToMapAndCloneAreMethods()
    {
        CoreFixture fixture = new();
        RecordValue item = Todo().Create([V.I(1), V.S("x")], []);
        ScriptValue copy = await fixture.Method(item, "With", new CallArguments { Named = [new("Done", V.B(true))] });
        V.Eq(V.B(true), fixture.Property(copy, "Done"));
        MapValue map = (MapValue)await fixture.Method(item, "ToMap", new CallArguments { Named = [new("keyStyle", BuiltinEnumerations.KeyStyle.Member("SnakeCase"))] });
        Assert.Equal(["identifier", "description", "done", "due_date", "priority"], map.Entries.Keys);
        V.Eq(item, await fixture.Method(item, "Clone"));
    }

    [Fact]
    public void ToMapUsesFieldNamesAndKeyStyles()
    {
        RecordValue item = Todo().Create([V.I(1), V.S("x")], []);
        Assert.Equal(["Identifier", "Description", "Done", "DueDate", "Priority"], item.ToMap().Entries.Keys);
        Assert.Equal(["identifier", "description", "done", "dueDate", "priority"], item.ToMap(BuiltinEnumerations.KeyStyle.Member("LowerCamelCase")).Entries.Keys);
        Assert.Equal(["identifier", "description", "done", "due-date", "priority"], item.ToMap(BuiltinEnumerations.KeyStyle.Member("KebabCase")).Entries.Keys);
    }

    [Fact]
    public void FromMapMatchesKeysIgnoringCaseUnderscoresAndHyphens()
    {
        RecordType type = new("Weather", [new RecordField { Name = "CurrentWeather", Type = ScriptType.FromName("Text")! }, new RecordField { Name = "FileSize", Type = ScriptType.FromName("Integer")! }]);
        RecordValue value = type.FromMap(V.M(("current_weather", V.S("sunny")), ("file-size", V.I(5))));
        V.Eq(V.S("sunny"), value.Get("CurrentWeather"));
        V.Eq(V.I(5), value.Get("FileSize"));
        V.Eq(V.I(6), type.FromMap(V.M(("CURRENTWEATHER", V.S("x")), ("fileSize", V.I(6)))).Get("FileSize"));
    }

    [Fact]
    public void FromMapConvertsTextToTheFieldTypes()
    {
        RecordType type = new("Row",
        [
            new RecordField { Name = "Count", Type = ScriptType.FromName("Integer")! },
            new RecordField { Name = "Ratio", Type = ScriptType.FromName("Number")! },
            new RecordField { Name = "Active", Type = ScriptType.FromName("Condition")! },
            new RecordField { Name = "Timeout", Type = ScriptType.FromName("Duration")! },
            new RecordField { Name = "Accent", Type = ScriptType.FromName("Color")! },
            new RecordField { Name = "Level", Type = ScriptType.ForEnumeration(priority) },
        ]);
        RecordValue row = type.FromMap(V.M(("Count", V.S("42")), ("Ratio", V.S("0.5")), ("Active", V.S("true")), ("Timeout", V.S("250Milliseconds")), ("Accent", V.S("#ff0000")), ("Level", V.S("High"))));
        V.Eq(V.I(42), row.Get("Count"));
        V.Eq(V.F(0.5), row.Get("Ratio"));
        V.Eq(V.B(true), row.Get("Active"));
        V.Eq(V.Ms(250), row.Get("Timeout"));
        V.Eq(new ColorValue(255, 0, 0), row.Get("Accent"));
        V.Eq(priority.Member("High"), row.Get("Level"));
    }

    [Fact]
    public void FromMapFillsDefaultsDropsUnknownKeysAndHonorsFormerNames()
    {
        RecordValue item = Todo().FromMap(V.M(("Identifier", V.I(1)), ("Description", V.S("x")), ("Removed", V.I(9)), ("Due", V.I(7))));
        V.Eq(V.B(false), item.Get("Done"));
        V.Eq(V.I(7), item.Get("DueDate"));
    }

    [Fact]
    public void FromMapReportsTheFieldThatIsMissingOrBad()
    {
        RecordType type = Todo();
        ScriptException missing = V.Throws("ValueError", () => type.FromMap(V.M(("Identifier", V.I(1)))));
        Assert.Contains("Description", missing.Message, StringComparison.Ordinal);
        ScriptException bad = V.Throws("ValueError", () => type.FromMap(V.M(("Identifier", V.S("abc")), ("Description", V.S("x")))));
        Assert.Contains("Identifier", bad.Message, StringComparison.Ordinal);
        V.Throws("ValueError", () => type.FromMap(V.M(("Identifier", V.I(1)), ("Description", V.S("x")), ("Priority", V.S("Nope")))));
    }

    [Fact]
    public void FromMapConvertsNestedRecordsAndLists()
    {
        RecordType line = new("Line", [new RecordField { Name = "Quantity", Type = ScriptType.FromName("Integer")! }]);
        RecordType order = new("Order",
        [
            new RecordField { Name = "Lines", Type = ScriptType.ListOf(ScriptType.ForRecord("Line", () => line)) },
            new RecordField { Name = "Main", Type = ScriptType.ForRecord("Line", () => line) },
        ]);
        RecordValue value = order.FromMap(V.M(("lines", V.L(V.M(("quantity", V.S("2"))), V.M(("quantity", V.I(3))))), ("main", V.M(("Quantity", V.S("1"))))));
        RecordValue first = (RecordValue)((ListValue)value.Get("Lines"))[0];
        V.Eq(V.I(2), first.Get("Quantity"));
        V.Eq(V.I(1), ((RecordValue)value.Get("Main")).Get("Quantity"));
    }

    [Fact]
    public async Task FromMapAndFieldsAreMembersOfTheRecordType()
    {
        RecordType type = Todo();
        ListValue fields = (ListValue)await ((FunctionValue)type.GetMember("Fields")).Callable.Invoke(CallArguments.Empty);
        Assert.Equal(5, fields.Count);
        ScriptValue value = await ((FunctionValue)type.GetMember("FromMap")).Callable.Invoke(CallArguments.Of(V.M(("identifier", V.I(1)), ("description", V.S("x")))));
        Assert.IsType<RecordValue>(value);
        ScriptValue fromJson = await ((FunctionValue)type.GetMember("FromJson")).Callable.Invoke(CallArguments.Of(V.S("{\"identifier\": 2, \"description\": \"y\", \"done\": true}")));
        V.Eq(V.B(true), new ValueOperations(new BuiltinRegistry()).GetMember(fromJson, "Done"));
        V.Throws("TypeError", () => type.GetMember("Nope"));
    }

    [Fact]
    public void KeyFieldAndFieldLookup()
    {
        RecordType type = Todo();
        Assert.Equal("Identifier", type.KeyField!.Name);
        Assert.Equal(2, type.IndexOf("Done"));
        Assert.Equal(-1, type.IndexOf("Nope"));
        V.Throws("ValueError", () => new RecordType("Bad", [new RecordField { Name = "A", Type = ScriptType.Any, IsKey = true }, new RecordField { Name = "B", Type = ScriptType.Any, IsKey = true }]));
        V.Throws("ValueError", () => new RecordType("Bad", [new RecordField { Name = "A", Type = ScriptType.Any }, new RecordField { Name = "A", Type = ScriptType.Any }]));
    }

    [Fact]
    public void RecordsDescribeAndDump()
    {
        RecordValue item = Todo().Create([V.I(1), V.S("Buy milk")], []);
        Assert.Equal("TodoItem(Identifier: 1, Description: \"Buy milk\", Done: false, DueDate: null, Priority: Priority.Low)", item.Describe());
        Assert.StartsWith("TodoItem(\n  Identifier: 1,\n  Description: \"Buy milk\",", item.Dump(), StringComparison.Ordinal);
    }

    [Fact]
    public void BuiltInRecordsAreRegisteredAndConstructible()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        Assert.NotNull(registry.FindRecord("TimeParts"));
        Assert.NotNull(registry.FindRecord("UrlParts"));
        Assert.NotNull(registry.FindRecord("XmlElement"));
        Assert.NotNull(registry.FindRecord("RegularExpressionMatch"));
        RecordValue element = BuiltinRecords.XmlElement.Create([], [new("Name", V.S("a"))]);
        V.Eq(V.S(string.Empty), element.Get("Text"));
        V.Eq(V.L(), element.Get("Children"));
    }
}
