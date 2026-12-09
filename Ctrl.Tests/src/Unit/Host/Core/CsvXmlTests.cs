namespace Markwardt.ControlScript.Tests;

public sealed class CsvXmlTests
{
    private readonly string document = "<root id=\"1\" xmlns:x=\"urn:x\"><item name=\"a\">One</item><item name=\"b\"><sub>Deep</sub></item><x:other x:flag=\"yes\"/><text>  hi  </text></root>";

    private readonly CoreFixture fixture = new();
    private readonly CsvFormat csv = new();
    private readonly XmlFormat xml = new();

    [Fact]
    public void CsvWithAHeaderGivesMapsOfStrings()
    {
        ScriptValue rows = csv.Parse("name,age\nAda,36\nBob,41\n");
        V.Eq(V.L(V.M(("name", V.S("Ada")), ("age", V.S("36"))), V.M(("name", V.S("Bob")), ("age", V.S("41")))), rows);
    }

    [Fact]
    public void CsvWithoutAHeaderGivesLists()
        => V.Eq(V.L(V.Strings("a", "b"), V.Strings("1", "2")), csv.Parse("a,b\n1,2", ",", false));

    [Fact]
    public void CsvHandlesQuotingEmbeddedBreaksAndLineEndings()
    {
        ScriptValue rows = csv.Parse("a,b\r\n\"x, y\",\"he said \"\"hi\"\"\"\r\n\"line1\nline2\",z\r\n");
        V.Eq(V.L(V.M(("a", V.S("x, y")), ("b", V.S("he said \"hi\""))), V.M(("a", V.S("line1\nline2")), ("b", V.S("z")))), rows);
    }

    [Fact]
    public void CsvHandlesEmptyCellsShortRowsAndBlankLines()
    {
        V.Eq(V.L(V.M(("a", V.S(string.Empty)), ("b", V.S("2")), ("c", V.S(string.Empty))), V.M(("a", V.S("1")), ("b", V.S(string.Empty)), ("c", V.S(string.Empty)))), csv.Parse("a,b,c\n,2,\n\n1\n"));
        V.Eq(V.L(), csv.Parse(string.Empty));
        V.Eq(V.L(), csv.Parse("a,b\n"));
        V.Eq(V.L(V.M(("a", V.S("1")), ("column2", V.S("2")))), csv.Parse("a\n1,2"));
        V.Eq(V.L(V.Strings(string.Empty)), csv.Parse("\"\"", ",", false));
        V.Eq(V.L(V.M(("a", V.S("1")))), csv.Parse("\uFEFFa\n1"));
    }

    [Fact]
    public void CsvUsesTheGivenDelimiter()
    {
        V.Eq(V.L(V.M(("a", V.S("1")), ("b", V.S("x,y")))), csv.Parse("a;b\n1;x,y", ";"));
        V.Eq(V.L(V.Strings("a", "b")), csv.Parse("a\tb", "\t", false));
        V.Throws("ValueError", () => csv.Parse("a", ";;"));
        V.Throws("ValueError", () => csv.Parse("a", "\""));
    }

    [Fact]
    public void CsvReportsUnterminatedQuotes()
    {
        ScriptException exception = V.Throws("ParseError", () => csv.Parse("a,b\n1,\"open\n2,3"));
        Assert.Contains("line 3", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void CsvSerializesMapsWithAHeader()
    {
        ListValue rows = V.L(V.M(("name", V.S("Ada")), ("note", V.S("a,b"))), V.M(("name", V.S("Bob")), ("note", V.Null)));
        Assert.Equal("name,note\nAda,\"a,b\"\nBob,\n", csv.Serialize(rows));
        Assert.Equal("note\n\"a,b\"\n\n", csv.Serialize(rows, ",", ["note"]));
        Assert.Equal("name;note\nAda;a,b\nBob;\n", csv.Serialize(rows, ";"));
    }

    [Fact]
    public void CsvSerializesListsWithoutAHeaderAndQuotesAsRequired()
    {
        Assert.Equal("1,\"say \"\"hi\"\"\",\"two\nlines\",\" pad\"\n", csv.Serialize(V.L(V.L(V.I(1), V.S("say \"hi\""), V.S("two\nlines"), V.S(" pad")))));
        Assert.Equal(string.Empty, csv.Serialize(V.L()));
        V.Throws("TypeError", () => csv.Serialize(V.L(V.I(1))));
        V.Throws("TypeError", () => csv.Serialize(V.I(1)));
    }

    [Fact]
    public void CsvRoundTrips()
    {
        ScriptValue rows = V.L(V.M(("a", V.S("x,\"y\"\nz")), ("b", V.S(" sp "))), V.M(("a", V.S(string.Empty)), ("b", V.S("1"))));
        V.Eq(rows, csv.Parse(csv.Serialize(rows)));
    }

    [Fact]
    public async Task CsvFunctionsAreRegistered()
    {
        V.Eq(V.L(V.M(("a", V.S("1")))), await fixture.Call("Csv", "Parse", V.S("a\n1")));
        V.Eq(V.L(V.Strings("a", "1")), await fixture.Call("Csv", "Parse", V.S("a;1"), V.S(";"), V.B(false)));
        V.Eq(V.S("a\n1\n"), await fixture.Call("Csv", "Serialize", V.L(V.M(("a", V.I(1))))));
        V.Eq(V.S("b,a\n,1\n"), await fixture.Call("Csv", "Serialize", V.L(V.M(("a", V.I(1)))), V.S(","), V.Strings("b", "a")));
    }

    [Fact]
    public void XmlParsesIntoElementRecords()
    {
        RecordValue root = xml.Parse(document);
        Assert.Equal("XmlElement", root.TypeName);
        V.Eq(V.S("root"), root.Get("Name"));
        V.Eq(V.M(("id", V.S("1"))), root.Get("Attributes"));
        ListValue children = (ListValue)root.Get("Children");
        Assert.Equal(4, children.Count);
        RecordValue first = (RecordValue)children[0];
        V.Eq(V.S("item"), first.Get("Name"));
        V.Eq(V.S("One"), first.Get("Text"));
        V.Eq(V.M(("name", V.S("a"))), first.Get("Attributes"));
        RecordValue other = (RecordValue)children[2];
        V.Eq(V.S("x:other"), other.Get("Name"));
        V.Eq(V.M(("x:flag", V.S("yes"))), other.Get("Attributes"));
        V.Eq(V.S("  hi  "), ((RecordValue)children[3]).Get("Text"));
        V.Eq(V.S(string.Empty), root.Get("Text"));
    }

    [Fact]
    public void XmlFindAllReturnsDescendantsInDocumentOrder()
    {
        RecordValue root = xml.Parse(document);
        Assert.Equal(["a", "b"], xml.FindAll(root, "item").Select(item => ((StringValue)((MapValue)item.Get("Attributes")).Get("name")).Text));
        Assert.Single(xml.FindAll(root, "sub"));
        Assert.Empty(xml.FindAll(root, "missing"));
        Assert.Empty(xml.FindAll(root, "root"));
    }

    [Fact]
    public void XmlParseErrorsCarryLineAndColumn()
    {
        ScriptException exception = V.Throws("ParseError", () => xml.Parse("<a>\n<b></a>"));
        MapValue data = (MapValue)exception.Error.Data;
        V.Eq(V.I(2), data.Get("line"));
        V.Throws("ParseError", () => xml.Parse(string.Empty));
    }

    [Fact]
    public void XmlRefusesDtds()
        => V.Throws("ParseError", () => xml.Parse("<!DOCTYPE a [<!ENTITY x SYSTEM \"file:///etc/passwd\">]><a>&x;</a>"));

    [Fact]
    public void XmlSerializesElementsWithIndentation()
    {
        RecordValue element = BuiltinRecords.XmlElement.Create([], [new("Name", V.S("root")), new("Attributes", V.M(("id", V.I(1)))), new("Children", V.L(BuiltinRecords.XmlElement.Create([], [new("Name", V.S("item")), new("Text", V.S("a & b"))])))]);
        Assert.Equal("<root id=\"1\">\n  <item>a &amp; b</item>\n</root>", xml.Serialize(element));
        Assert.Equal("<root id=\"1\"><item>a &amp; b</item></root>", xml.Serialize(element, 0));
        Assert.Equal("<root id=\"1\">\n    <item>a &amp; b</item>\n</root>", xml.Serialize(element, 4));
    }

    [Fact]
    public void XmlSerializesMapsAndRoundTrips()
    {
        MapValue map = V.M(("Name", V.S("a")), ("Text", V.S("t")));
        Assert.Equal("<a>t</a>", xml.Serialize(map, null));
        RecordValue root = xml.Parse("<r k=\"v\"><c>1</c><c>2</c></r>");
        RecordValue again = xml.Parse(xml.Serialize(root));
        V.Eq(root, again);
    }

    [Fact]
    public void XmlRejectsInvalidNamesAndTypes()
    {
        V.Throws("ValueError", () => xml.Serialize(V.M(("Name", V.S("not valid")))));
        V.Throws("ValueError", () => xml.Serialize(V.M(("Name", V.S("a")), ("Attributes", V.M(("bad name", V.S("x")))))));
        V.Throws("ValueError", () => xml.Serialize(V.M()));
        V.Throws("TypeError", () => xml.Serialize(V.I(1)));
    }

    [Fact]
    public async Task XmlFunctionsAreRegistered()
    {
        RecordValue root = (RecordValue)await fixture.Call("Xml", "Parse", V.S("<r><c/><c/></r>"));
        Assert.Equal(2, ((ListValue)await fixture.Call("Xml", "FindAll", root, V.S("c"))).Count);
        V.Eq(V.S("<r>\n  <c />\n  <c />\n</r>"), await fixture.Call("Xml", "Serialize", root));
    }
}
