namespace Markwardt.ControlScript.Tests;

public sealed class ApplicationNamesTests
{
    private readonly IApplicationNames names = new ApplicationNames();

    [Theory]
    [InlineData("Disk Usage", "/s/Disks.ctrl", "disk-usage")]
    [InlineData("Todos", "/s/Todo.ctrl", "todos")]
    [InlineData(null, "/s/Greeting.ctrl", "greeting")]
    [InlineData("", "/s/My Script.ctrl", "my-script")]
    [InlineData("  Trim Me  ", "/s/x.ctrl", "trim-me")]
    [InlineData("a/b\\c", "/s/x.ctrl", "a-b-c")]
    [InlineData("Ünïcode Näme", "/s/x.ctrl", "n-code-n-me")]
    [InlineData("v1.2_beta-3", "/s/x.ctrl", "v1.2_beta-3")]
    [InlineData("...", "/s/x.ctrl", "script")]
    [InlineData("!!!", "/s/x.ctrl", "script")]
    public void StorageNameIsFileSafe(string? application, string file, string expected)
        => Assert.Equal(expected, names.StorageName(application, file));

    [Fact]
    public void StorageNameOnlyUsesLettersDigitsAndSeparators()
        => Assert.Matches("^[a-z0-9._-]+$", names.StorageName("Weird / Name ?? 42", "/s/x.ctrl"));
}
