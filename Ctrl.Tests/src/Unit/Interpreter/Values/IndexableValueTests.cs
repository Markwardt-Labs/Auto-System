namespace Markwardt.ControlScript.Tests;

public sealed class IndexableValueTests
{
    private sealed class Table : ScriptValue, IIndexable
    {
        public override string TypeName => "Table";

        public override bool ValueEquals(ScriptValue other)
            => ReferenceEquals(this, other);

        public override int ValueHash()
            => 1;

        public ScriptValue GetIndex(ScriptValue index)
            => index is TextValue text ? new TextValue(text.Text + "!") : throw ScriptException.TypeError("no");

        internal override void DescribeInto(StringBuilder builder, HashSet<ScriptValue> visiting)
            => builder.Append("<Table>");
    }

    private readonly ScriptHarness harness = new();

    [Fact]
    public void IndexingAnIndexableValueCallsItsHook()
        => Assert.Equal("a!", harness.Operations.Index(new Table(), new TextValue("a")).ToText());

    [Fact]
    public void TheHookMayThrow()
        => Assert.Throws<ScriptException>(() => harness.Operations.Index(new Table(), new IntegerValue(1)));

    [Fact]
    public void ValuesWithoutTheHookStillFail()
        => Assert.Equal("TypeError", Assert.Throws<ScriptException>(() => harness.Operations.Index(ConditionValue.True, new IntegerValue(0))).Error.Kind.Name);

    [Fact]
    public void ListsAndMapsAreUnaffected()
    {
        Assert.Equal("2", harness.Operations.Index(ListValue.Of([new IntegerValue(1), new IntegerValue(2)]), new IntegerValue(1)).ToText());
        Assert.Equal("5", harness.Operations.Index(MapValue.Of([new("k", new IntegerValue(5))]), new TextValue("k")).ToText());
    }
}
