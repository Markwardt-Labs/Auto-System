namespace Markwardt.ControlScript.Tests;

public sealed class JsonYamlTomlTests
{
    private readonly CoreFixture fixture = new();
    private readonly JsonFormat json = new();
    private readonly YamlFormat yaml = new();
    private readonly TomlFormat toml = new();

    private RecordType Settings()
        => new("Settings",
        [
            new RecordField { Name = "Sha256", Type = ScriptType.FromName("String")! },
            new RecordField { Name = "FileSize", Type = ScriptType.FromName("Integer")! },
            new RecordField { Name = "Accent", Type = ScriptType.FromName("Color")! },
            new RecordField { Name = "Timeout", Type = ScriptType.FromName("Duration")! },
            new RecordField { Name = "Level", Type = ScriptType.ForEnumeration(BuiltinEnumerations.LogLevel) },
        ]);

    [Fact]
    public void JsonParsesIntoScriptValues()
    {
        ScriptValue value = json.Parse("{\"Name\": \"x\", \"a\": 1, \"b\": 1.0, \"c\": 1e3, \"d\": [true, null, -2], \"e\": {\"f\": 2.5}, \"big\": 12345678901234567890}");
        MapValue map = (MapValue)value;
        Assert.Equal(["Name", "a", "b", "c", "d", "e", "big"], map.Entries.Keys);
        Assert.IsType<IntegerValue>(map.Get("a"));
        Assert.IsType<FloatValue>(map.Get("b"));
        Assert.IsType<FloatValue>(map.Get("c"));
        V.Eq(V.F(1000), map.Get("c"));
        V.Eq(V.L(V.B(true), V.Null, V.I(-2)), map.Get("d"));
        V.Eq(V.M(("f", V.F(2.5))), map.Get("e"));
        Assert.IsType<FloatValue>(map.Get("big"));
        V.Eq(V.S("text"), json.Parse("\"text\""));
        V.Eq(V.Null, json.Parse("null"));
    }

    [Fact]
    public void JsonParseErrorsCarryLineAndColumn()
    {
        ScriptException exception = V.Throws("ParseError", () => json.Parse("{\n  \"a\": \n}"));
        MapValue data = (MapValue)exception.Error.Data;
        V.Eq(V.I(3), data.Get("line"));
        Assert.Contains("line 3", exception.Message, StringComparison.Ordinal);
        V.Throws("ParseError", () => json.Parse(string.Empty));
        V.Throws("ParseError", () => json.Parse("{\"a\": 1,}"));
        V.Throws("ParseError", () => json.Parse("// comment\n1"));
    }

    [Fact]
    public void JsonSerializesCompactAndIndented()
    {
        MapValue value = V.M(("a", V.I(1)), ("b", V.L(V.S("x"), V.Null, V.B(true))), ("c", V.M()));
        Assert.Equal("{\"a\":1,\"b\":[\"x\",null,true],\"c\":{}}", json.Serialize(value));
        Assert.Equal("{\n  \"a\": 1,\n  \"b\": [\n    \"x\",\n    null,\n    true\n  ],\n  \"c\": {}\n}", json.Serialize(value, 2));
        Assert.Equal("{\n    \"a\": 1\n}", json.Serialize(V.M(("a", V.I(1))), 4));
    }

    [Fact]
    public void JsonKeepsFloatsAsFloatsAndDoesNotEscapeText()
    {
        Assert.Equal("[1.0,2.5,1E+21]", json.Serialize(V.L(V.F(1), V.F(2.5), V.F(1e21))));
        Assert.Equal("\"h\u00E9llo <b> \\\"q\\\" \\n\"", json.Serialize(V.S("h\u00E9llo <b> \"q\" \n")));
        V.Eq(V.L(V.I(1), V.F(2.0)), json.Parse(json.Serialize(V.L(V.I(1), V.F(2)))));
    }

    [Fact]
    public void JsonSerializesRecordsEnumerationsColorsAndDurations()
    {
        RecordValue settings = Settings().Create([V.S("abc"), V.I(5), new ColorValue(255, 0, 0, 128), V.Ms(1500), BuiltinEnumerations.LogLevel.Member("Warning")], []);
        Assert.Equal("{\"Sha256\":\"abc\",\"FileSize\":5,\"Accent\":\"#ff000080\",\"Timeout\":1500,\"Level\":\"Warning\"}", json.Serialize(settings));
        Assert.Equal("{\"sha256\":\"abc\",\"fileSize\":5,\"accent\":\"#ff000080\",\"timeout\":1500,\"level\":\"Warning\"}", json.Serialize(settings, null, BuiltinEnumerations.KeyStyle.Member("LowerCamelCase")));
        Assert.Contains("\"file_size\":5", json.Serialize(settings, null, BuiltinEnumerations.KeyStyle.Member("SnakeCase")), StringComparison.Ordinal);
        Assert.Contains("\"file-size\":5", json.Serialize(settings, null, BuiltinEnumerations.KeyStyle.Member("KebabCase")), StringComparison.Ordinal);
        Assert.Equal("{\"my_key\":{\"inner_key\":1}}", json.Serialize(V.M(("myKey", V.M(("InnerKey", V.I(1))))), null, BuiltinEnumerations.KeyStyle.Member("SnakeCase")));
        Assert.Equal("0.25", json.Serialize(V.Ms(0.25)));
    }

    [Fact]
    public void JsonRoundTripsThroughFromJsonWithKeyStyles()
    {
        RecordType type = Settings();
        RecordValue settings = type.Create([V.S("abc"), V.I(5), new ColorValue(255, 0, 0, 128), V.Ms(1500), BuiltinEnumerations.LogLevel.Member("Warning")], []);
        string text = json.Serialize(settings, null, BuiltinEnumerations.KeyStyle.Member("SnakeCase"));
        V.Eq(settings, type.FromMap((MapValue)json.Parse(text)));
    }

    [Fact]
    public void JsonRejectsValuesItCannotWrite()
    {
        V.Throws("TypeError", () => json.Serialize(V.L(V.Fn(_ => V.Null))));
        V.Throws("TypeError", () => json.Serialize(SetValue.Of([V.I(1)])));
        V.Throws("TypeError", () => json.Serialize(new PercentValue(5)));
        V.Throws("ValueError", () => json.Serialize(V.F(double.NaN)));
        V.Throws("ValueError", () => json.Serialize(V.F(double.PositiveInfinity)));
        ListValue cyclic = new();
        cyclic.Add(cyclic);
        V.Throws("TypeError", () => json.Serialize(cyclic));
        ListValue shared = V.Ints(1);
        Assert.Equal("[[1],[1]]", json.Serialize(V.L(shared, shared)));
    }

    [Fact]
    public async Task JsonFunctionsAreRegistered()
    {
        V.Eq(V.M(("a", V.I(1))), await fixture.Call("Json", "Parse", V.S("{\"a\":1}")));
        V.Eq(V.S("{\"a_b\":1}"), await fixture.Call("Json", "Serialize", V.M(("aB", V.I(1))), V.Null, BuiltinEnumerations.KeyStyle.Member("SnakeCase")));
        V.Eq(V.S("[\n  1\n]"), await fixture.Call("Json", "Serialize", V.Ints(1), V.I(2)));
        await V.ThrowsTask("ValueError", async () => await fixture.Call("Json", "Serialize", V.Ints(1), V.I(99)));
    }

    [Fact]
    public void YamlParsesScalarsAndCollections()
    {
        MapValue map = (MapValue)yaml.Parse("name: Test\ncount: 3\nratio: 1.5\nenabled: true\noff: False\nnothing: null\ntilde: ~\nempty:\nhex: 0x1F\nlist:\n  - a\n  - 2\n  - {x: 1}\nnested:\n  key: \"quoted: yes\"\n  number_text: \"42\"\n  single: 'true'\ninline: [1, 2]\nneg: -5\nfloat_exp: 1e3\nversion: 1.2.3\ndate: 2026-11-21\n");
        V.Eq(V.S("Test"), map.Get("name"));
        Assert.IsType<IntegerValue>(map.Get("count"));
        V.Eq(V.I(3), map.Get("count"));
        V.Eq(V.F(1.5), map.Get("ratio"));
        V.Eq(V.B(true), map.Get("enabled"));
        V.Eq(V.B(false), map.Get("off"));
        V.Eq(V.Null, map.Get("nothing"));
        V.Eq(V.Null, map.Get("tilde"));
        V.Eq(V.Null, map.Get("empty"));
        V.Eq(V.I(31), map.Get("hex"));
        V.Eq(V.L(V.S("a"), V.I(2), V.M(("x", V.I(1)))), map.Get("list"));
        V.Eq(V.M(("key", V.S("quoted: yes")), ("number_text", V.S("42")), ("single", V.S("true"))), map.Get("nested"));
        V.Eq(V.Ints(1, 2), map.Get("inline"));
        V.Eq(V.I(-5), map.Get("neg"));
        V.Eq(V.F(1000), map.Get("float_exp"));
        V.Eq(V.S("1.2.3"), map.Get("version"));
        V.Eq(V.S("2026-11-21"), map.Get("date"));
    }

    [Fact]
    public void YamlParsesEmptyDocumentsAndMultilineStrings()
    {
        V.Eq(V.Null, yaml.Parse(string.Empty));
        V.Eq(V.S("one\ntwo\n"), ((MapValue)yaml.Parse("text: |\n  one\n  two\n")).Get("text"));
        V.Eq(V.L(V.I(1)), yaml.Parse("- 1"));
        V.Eq(V.S("plain"), yaml.Parse("plain"));
    }

    [Fact]
    public void YamlParseErrorsCarryLineAndColumn()
    {
        ScriptException exception = V.Throws("ParseError", () => yaml.Parse("a: 1\n  b: 2"));
        Assert.Contains("line 2", exception.Message, StringComparison.Ordinal);
        V.Eq(V.I(2), ((MapValue)exception.Error.Data).Get("line"));
        V.Throws("ParseError", () => yaml.Parse("a: [1, 2\nb: 3"));
        V.Throws("ParseError", () => yaml.Parse("a: b: c"));
    }

    [Fact]
    public void YamlSerializesBlockStyle()
    {
        MapValue value = V.M(("name", V.S("x")), ("n", V.I(1)), ("f", V.F(2)), ("list", V.L(V.I(1), V.S("two"))), ("nested", V.M(("a", V.B(true)), ("b", V.Null))), ("empty", V.L()), ("emptyMap", V.M()));
        Assert.Equal("name: x\nn: 1\nf: 2.0\nlist:\n- 1\n- two\nnested:\n  a: true\n  b: null\nempty: []\nemptyMap: {}\n", yaml.Serialize(value));
    }

    [Fact]
    public void YamlQuotesStringsThatWouldChangeMeaning()
    {
        string text = yaml.Serialize(V.L(V.S("true"), V.S("42"), V.S("1.5"), V.S("null"), V.S(string.Empty), V.S("a: b"), V.S("# c"), V.S(" lead"), V.S("x\ny"), V.S("- dash"), V.S("plain text")));
        Assert.Equal("- \"true\"\n- \"42\"\n- \"1.5\"\n- \"null\"\n- \"\"\n- \"a: b\"\n- \"# c\"\n- \" lead\"\n- \"x\\ny\"\n- \"- dash\"\n- plain text\n", text);
    }

    [Fact]
    public void YamlRoundTripsNestedStructures()
    {
        ScriptValue[] values =
        [
            V.M(("a", V.L(V.M(("x", V.I(1)), ("y", V.L(V.Ints(1, 2), V.M()))), V.S("s"), V.L())), ("b", V.M(("c", V.M(("d", V.S("true")))))), ("e", V.S("multi\nline")), ("f key", V.F(0.1))),
            V.L(V.L(V.L(V.I(1)))),
            V.L(V.M(("k", V.S("v")), ("k2", V.L(V.S("z"))))),
            V.S("just text"),
            V.I(5),
            V.L(),
            V.M(),
        ];
        foreach (ScriptValue value in values)
        {
            V.Eq(value, yaml.Parse(yaml.Serialize(value)));
        }
    }

    [Fact]
    public void YamlSerializesRecordsWithKeyStyle()
    {
        RecordValue settings = Settings().Create([V.S("abc"), V.I(5), new ColorValue(255, 0, 0), V.Ms(1500), BuiltinEnumerations.LogLevel.Member("Warning")], []);
        Assert.Equal("sha256: abc\nfileSize: 5\naccent: \"#ff0000ff\"\ntimeout: 1500\nlevel: Warning\n", yaml.Serialize(settings, BuiltinEnumerations.KeyStyle.Member("LowerCamelCase")));
        V.Throws("TypeError", () => yaml.Serialize(V.Fn(_ => V.Null)));
    }

    [Fact]
    public async Task YamlAndTomlFunctionsAreRegistered()
    {
        V.Eq(V.M(("a", V.I(1))), await fixture.Call("Yaml", "Parse", V.S("a: 1")));
        V.Eq(V.S("a_b: 1\n"), await fixture.Call("Yaml", "Serialize", V.M(("aB", V.I(1))), BuiltinEnumerations.KeyStyle.Member("SnakeCase")));
        V.Eq(V.M(("a", V.I(1))), await fixture.Call("Toml", "Parse", V.S("a = 1")));
        V.Eq(V.S("a_b = 1\n"), await fixture.Call("Toml", "Serialize", V.M(("aB", V.I(1))), BuiltinEnumerations.KeyStyle.Member("SnakeCase")));
    }

    [Fact]
    public void TomlParsesTablesArraysAndDates()
    {
        MapValue map = (MapValue)toml.Parse("title = \"T\"\ncount = 3\nratio = 1.5\non = true\nlist = [1, 2, 3]\nwhen = 2026-11-21T14:30:05Z\nday = 2026-11-21\n\n[server]\nhost = \"h\"\nport = 80\n\n[server.tls]\nenabled = false\n\n[[items]]\nname = \"a\"\n\n[[items]]\nname = \"b\"\n");
        V.Eq(V.S("T"), map.Get("title"));
        Assert.IsType<IntegerValue>(map.Get("count"));
        V.Eq(V.F(1.5), map.Get("ratio"));
        V.Eq(V.B(true), map.Get("on"));
        V.Eq(V.Ints(1, 2, 3), map.Get("list"));
        Assert.IsType<StringValue>(map.Get("when"));
        Assert.Contains("2026-11-21", map.Get("when").ToText(), StringComparison.Ordinal);
        Assert.Contains("2026-11-21", map.Get("day").ToText(), StringComparison.Ordinal);
        V.Eq(V.M(("host", V.S("h")), ("port", V.I(80)), ("tls", V.M(("enabled", V.B(false))))), map.Get("server"));
        V.Eq(V.L(V.M(("name", V.S("a"))), V.M(("name", V.S("b")))), map.Get("items"));
    }

    [Fact]
    public void TomlParseErrorsCarryLineAndColumn()
    {
        ScriptException exception = V.Throws("ParseError", () => toml.Parse("a = 1\nb = = 2\n"));
        Assert.Contains("line 2", exception.Message, StringComparison.Ordinal);
        MapValue data = (MapValue)exception.Error.Data;
        V.Eq(V.I(2), data.Get("line"));
    }

    [Fact]
    public void TomlSerializesAndRoundTrips()
    {
        MapValue value = V.M(("title", V.S("T")), ("count", V.I(3)), ("ratio", V.F(1.5)), ("list", V.Ints(1, 2)), ("server", V.M(("host", V.S("h")), ("tls", V.M(("enabled", V.B(false)))))), ("items", V.L(V.M(("name", V.S("a"))), V.M(("name", V.S("b"))))), ("mixed", V.L()));
        string text = toml.Serialize(value);
        Assert.Contains("title = \"T\"", text, StringComparison.Ordinal);
        Assert.Contains("[server]", text, StringComparison.Ordinal);
        Assert.Contains("[[items]]", text, StringComparison.Ordinal);
        V.Eq(value, toml.Parse(text));
    }

    [Fact]
    public void TomlRejectsNullsAndNonMaps()
    {
        V.Throws("TypeError", () => toml.Serialize(V.M(("a", V.Null))));
        V.Throws("TypeError", () => toml.Serialize(V.Ints(1)));
        Assert.Equal("fileSize = 5\n", toml.Serialize(V.M(("FileSize", V.I(5))), BuiltinEnumerations.KeyStyle.Member("LowerCamelCase")));
    }
}
