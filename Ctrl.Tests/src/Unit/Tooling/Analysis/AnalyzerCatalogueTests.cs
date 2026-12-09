namespace Markwardt.ControlScript.Tests;

[Trait("Category", "Slow")]
public sealed class AnalyzerCatalogueTests
{
    public AnalyzerCatalogueTests()
        => fixture.Source.Add("/app/Helper.ctrl", "function Twice(value) => value * 2\nprivate function Hidden(value) => value\n");

    private readonly ToolingFixture fixture = new();

    [Theory]
    [ClassData(typeof(AnalyzerCatalogueCases))]
    public async Task Reports_exactly_the_expected_codes(string name, string script, string expected)
    {
        IReadOnlyList<string> codes = [.. (await fixture.Codes(script.Replace("<TAB>", "\t"))).Distinct().Order(StringComparer.Ordinal)];
        string[] wanted = expected.Length == 0 ? [] : [.. expected.Split(',').Order(StringComparer.Ordinal)];
        Assert.True(wanted.SequenceEqual(codes), $"{name}: expected [{expected}] but got [{string.Join(",", codes)}]");
    }
}
