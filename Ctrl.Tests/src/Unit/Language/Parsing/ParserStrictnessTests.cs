namespace Markwardt.ControlScript.Tests;

public sealed class ParserStrictnessTests
{
    private readonly ParserFixture fixture = new();

    [Theory]
    [ClassData(typeof(ParserStrictnessCases))]
    public void ParsesOrRejectsLikeTheSpecification(string mode, string source, bool mustParse, string expectedText, string description)
    {
        ParseResult result = fixture.Parse(source, Enum.Parse<ParseMode>(mode));
        string? error = fixture.DescribeFirstError(result);

        if (mustParse)
        {
            Assert.True(error is null, $"{description}: expected no error but got {error}");
            return;
        }

        Assert.True(error is not null, $"{description}: expected an error");
        Assert.True(
            expectedText.Length == 0 || error.Contains(expectedText, StringComparison.OrdinalIgnoreCase),
            $"{description}: expected an error containing '{expectedText}' but got {error}");
    }
}
