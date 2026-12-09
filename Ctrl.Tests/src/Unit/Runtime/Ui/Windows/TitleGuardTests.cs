namespace Markwardt.ControlScript.Tests;

public sealed class TitleGuardTests
{
    private readonly TitleGuard guard = new();

    [Theory]
    [InlineData("Notes", "Notes")]
    [InlineData("ctrl editor", "ctrl editor")]
    [InlineData("consent", "consent")]
    [InlineData("My ctrl", "My ctrl")]
    public void OrdinaryTitlesAreKept(string title, string expected)
        => Assert.Equal(expected, guard.Safe(title, "fallback"));

    [Theory]
    [InlineData("ctrl")]
    [InlineData("Ctrl")]
    [InlineData("CTRL")]
    [InlineData("  ctrl")]
    [InlineData("ctrl  ")]
    [InlineData("\tctrl\t")]
    public void CtrlInAnyCaseOrPaddingIsReplaced(string title)
        => Assert.Equal("fallback", guard.Safe(title, "fallback"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MissingTitlesUseTheFallback(string? title)
        => Assert.Equal("fallback", guard.Safe(title, "fallback"));
}
