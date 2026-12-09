namespace Markwardt.ControlScript.Tests;

public sealed class ExecLineTests
{
    private readonly ExecLine exec = new();

    private readonly DesktopEntry entry = new() { Id = "app.desktop", FilePath = "/usr/share/applications/app.desktop", Name = "My App", Icon = "my-icon" };

    private string? Join(string value)
        => exec.Parse(value, entry) is { } parts ? string.Join('|', parts) : null;

    [Theory]
    [InlineData("firefox", "firefox")]
    [InlineData("firefox %u", "firefox")]
    [InlineData("firefox %U", "firefox")]
    [InlineData("gedit %f", "gedit")]
    [InlineData("gedit %F", "gedit")]
    [InlineData("app --flag %f --other", "app|--flag|--other")]
    [InlineData("app %d %D %n %N %v %m", "app")]
    [InlineData("env FOO=bar app", "env|FOO=bar|app")]
    [InlineData("app   a   b", "app|a|b")]
    [InlineData("app\ta", "app|a")]
    public void FieldCodesForFilesAndUrlsAreDropped(string value, string expected)
        => Assert.Equal(expected, Join(value));

    [Theory]
    [InlineData("app %i", "app|--icon|my-icon")]
    [InlineData("app %c", "app|My App")]
    [InlineData("app %k", "app|/usr/share/applications/app.desktop")]
    [InlineData("app %%", "app|%")]
    [InlineData("app --name=%c", "app|--name=My App")]
    [InlineData("app --file=%f", "app|--file=")]
    [InlineData("app 100%%", "app|100%")]
    public void OtherFieldCodesAreExpanded(string value, string expected)
        => Assert.Equal(expected, Join(value));

    [Fact]
    public void WithoutAnIconTheIconCodeVanishes()
        => Assert.Equal("app", string.Join('|', exec.Parse("app %i", entry with { Icon = string.Empty })!));

    [Theory]
    [InlineData("\"/opt/My App/run\" --flag %F", "/opt/My App/run|--flag")]
    [InlineData("app \"a b\" c", "app|a b|c")]
    [InlineData("app \"a \\\"quoted\\\" b\"", "app|a \"quoted\" b")]
    [InlineData("app \"cost \\$5\"", "app|cost $5")]
    [InlineData("app \"back\\\\slash\"", "app|back\\slash")]
    [InlineData("app \"\"", "app|")]
    [InlineData("app \"%f\"", "app|")]
    [InlineData("app pre\"fix ed\"post", "app|prefix edpost")]
    [InlineData("app '%f'", "app|''")]
    public void QuotingFollowsTheSpecification(string value, string expected)
        => Assert.Equal(expected, Join(value) ?? "<null>");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("%f")]
    [InlineData("\"unterminated app")]
    [InlineData("app %z")]
    [InlineData("app %")]
    [InlineData("app %q %f")]
    public void InvalidValuesAreRejected(string value)
        => Assert.Null(exec.Parse(value, entry));

    [Fact]
    public void ShellMetacharactersStayLiteral()
        => Assert.Equal("app|a;b|$(id)|`id`|>x|&&", Join("app a;b $(id) `id` >x &&"));

    [Fact]
    public void ThePercentCodeInsideQuotesIsStillExpanded()
        => Assert.Equal("app|x My App y", Join("app \"x %c y\""));
}
