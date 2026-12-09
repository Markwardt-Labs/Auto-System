namespace Markwardt.ControlScript.Tests;

public sealed class EnumerationTests
{
    private readonly EnumerationType page = new("Page", [new("Overview", null), new("Details", null), new("Settings", null)]);

    [Fact]
    public void MembersGetTheirPositionAsValueByDefault()
    {
        V.Eq(V.I(0), page.Member("Overview").Value);
        V.Eq(V.I(2), page.Member("Settings").Value);
        Assert.Equal(["Overview", "Details", "Settings"], page.Members.Select(member => member.Name));
    }

    [Fact]
    public void MembersCanCarryLiteralValues()
    {
        EnumerationType priority = new("Priority", [new("Low", V.I(1)), new("Normal", V.I(5)), new("Name", V.S("text"))]);
        V.Eq(V.I(5), priority.Member("Normal").Value);
        V.Eq(V.S("text"), priority.Member("Name").Value);
        Assert.Equal(2, priority.Member("Name").Position);
    }

    [Fact]
    public void MembersAreValuesOfTheEnumerationTypeComparedByIdentity()
    {
        EnumerationMember member = page.Member("Details");
        Assert.Equal("Page", member.TypeName);
        Assert.Same(member, page.Member("Details"));
        V.Ne(member, page.Member("Overview"));
        V.Eq(member, member);
    }

    [Fact]
    public void ToStringGivesTheNameAndNameAndValueAreProperties()
    {
        CoreFixture fixture = new();
        EnumerationMember member = page.Member("Details");
        Assert.Equal("Details", member.ToText());
        V.Eq(V.S("Details"), fixture.Operations.GetMember(member, "Name"));
        V.Eq(V.I(1), fixture.Operations.GetMember(member, "Value"));
    }

    [Fact]
    public void DuplicateMembersAreRejected()
        => V.Throws("ValueError", () => new EnumerationType("Bad", [new("A", null), new("A", null)]));

    [Fact]
    public void ParseTurnsNamesIntoMembers()
    {
        Assert.Same(page.Member("Details"), page.Parse("Details"));
        Assert.Same(page.Member("Details"), page.Parse("  details "));
    }

    [Fact]
    public void ParseThrowsForUnknownNamesUnlessAFallbackIsGiven()
    {
        ScriptException exception = V.Throws("ValueError", () => page.Parse("Detail"));
        Assert.Contains("Details", exception.Message, StringComparison.Ordinal);
        Assert.Same(page.Member("Overview"), page.Parse("Nope", page.Member("Overview")));
        V.Eq(V.Null, page.Parse("Nope", V.Null));
    }

    [Fact]
    public async Task TheEnumerationItselfHasMembersAndParse()
    {
        CoreFixture fixture = new();
        V.Eq(V.L(page.Member("Overview"), page.Member("Details"), page.Member("Settings")), await ((FunctionValue)page.GetMember("Members")).Callable.Invoke(CallArguments.Empty));
        V.Eq(page.Member("Settings"), await ((FunctionValue)page.GetMember("Parse")).Callable.Invoke(CallArguments.Of(V.S("Settings"))));
        V.Eq(page.Member("Overview"), await ((FunctionValue)page.GetMember("Parse")).Callable.Invoke(CallArguments.Of(V.S("zzz"), page.Member("Overview"))));
        V.Eq(page.Member("Overview"), fixture.Operations.GetMember(page, "Overview"));
        V.Throws("TypeError", () => page.GetMember("Missing"));
    }

    [Fact]
    public void ErrorKindContainsEveryBuiltInKind()
    {
        string[] expected = ["TypeError", "ValueError", "IndexError", "ReferenceError", "ArithmeticError", "MatchError", "StackError", "CycleError", "ParseError", "InputOutputError", "ProcessError", "PermissionError", "TimeoutError", "CancelledError", "NetworkError", "DatabaseError", "UnsupportedError", "NotFoundError", "AssertionError", "UserError"];
        Assert.Equal(expected, BuiltinEnumerations.ErrorKind.Members.Select(member => member.Name));
    }

    [Fact]
    public void TheLibraryEnumerationsAreDefinedWithTheirValues()
    {
        Assert.Equal(["Iso8601", "Date", "Time", "DateTime", "FileName", "Rfc1123"], BuiltinEnumerations.TimeFormat.Members.Select(member => member.Name));
        Assert.Equal(["AsWritten", "LowerCamelCase", "SnakeCase", "KebabCase"], BuiltinEnumerations.KeyStyle.Members.Select(member => member.Name));
        Assert.Equal(["Md5", "Sha1", "Sha256", "Sha512"], BuiltinEnumerations.HashAlgorithm.Members.Select(member => member.Name));
        V.Eq(V.I(64), BuiltinEnumerations.ExitCode.Member("UsageError").Value);
        V.Eq(V.I(77), BuiltinEnumerations.ExitCode.Member("PermissionDenied").Value);
        V.Eq(V.I(700), BuiltinEnumerations.Find("FontWeight")!.Member("Bold").Value);
        V.Eq(V.I(100), BuiltinEnumerations.Find("FontWeight")!.Member("Thin").Value);
        Assert.Equal(20, BuiltinEnumerations.Permission.Members.Count);
        Assert.Equal(7, BuiltinEnumerations.Weekday.Members.Count);
        Assert.Equal("Sunday", BuiltinEnumerations.Weekday.Members[0].Name);
    }

    [Fact]
    public void KeyHasLettersDigitsFunctionKeysAndPunctuation()
    {
        EnumerationType key = BuiltinEnumerations.Key;
        Assert.NotNull(key.Find("A"));
        Assert.NotNull(key.Find("Z"));
        Assert.NotNull(key.Find("Digit0"));
        Assert.NotNull(key.Find("Digit9"));
        Assert.NotNull(key.Find("F1"));
        Assert.NotNull(key.Find("F24"));
        Assert.Null(key.Find("F25"));
        foreach (string name in new[] { "Left", "PageDown", "Backspace", "Enter", "Space", "BracketLeft", "Backquote", "Equals" })
        {
            Assert.NotNull(key.Find(name));
        }
    }

    [Fact]
    public void EveryEnumerationOfTheLibraryTableExists()
    {
        string[] names = ["Alignment", "Justification", "PositionMode", "OverflowMode", "SizeMode", "Orientation", "TextAlignment", "TextDecoration", "FontWeight", "FontStyle", "CursorShape", "Easing", "WindowKind", "ButtonVariant", "ProgressVariant", "ImageFit", "ScrollAxis", "ScrollbarVisibility", "SortDirection", "MouseButton", "ModifierKey", "Key", "DialogButton", "InstanceStatus", "FileChangeKind", "Signal", "HttpMethod", "HashAlgorithm", "NotificationUrgency", "DesktopCapability", "SessionKind", "AccessibleRole", "MessageBus", "Permission", "ErrorKind", "LogLevel", "TimeFormat", "KeyStyle", "ExitCode", "InputKind", "DesktopEnvironment", "Platform", "Architecture", "Weekday"];
        foreach (string name in names)
        {
            Assert.NotNull(BuiltinEnumerations.Find(name));
        }

        Assert.Equal(names.Length, BuiltinEnumerations.All.Count);
    }

    [Theory]
    [InlineData("FileSize", "AsWritten", "FileSize")]
    [InlineData("FileSize", "LowerCamelCase", "fileSize")]
    [InlineData("FileSize", "SnakeCase", "file_size")]
    [InlineData("FileSize", "KebabCase", "file-size")]
    [InlineData("Sha256", "LowerCamelCase", "sha256")]
    [InlineData("Sha256", "SnakeCase", "sha256")]
    [InlineData("HttpServerUrl", "SnakeCase", "http_server_url")]
    [InlineData("HTTPServer", "SnakeCase", "http_server")]
    [InlineData("already_snake", "LowerCamelCase", "alreadySnake")]
    [InlineData("kebab-case-key", "SnakeCase", "kebab_case_key")]
    [InlineData("two words", "LowerCamelCase", "twoWords")]
    [InlineData("X", "SnakeCase", "x")]
    public void KeyStylesRewriteKeys(string key, string style, string expected)
        => Assert.Equal(expected, BuiltinEnumerations.KeyStyle.Member(style).RewriteKey(key));

    [Fact]
    public void NameSuggestionsFindTheNearestNames()
    {
        string[] names = ["ToUpperCase", "ToLowerCase", "Trim", "TrimStart"];
        Assert.Equal("ToLowerCase", names.Nearest("ToLower").First());
        Assert.Equal(["Trim"], names.Nearest("Trimm").Take(1));
        Assert.Empty(names.Nearest("Completely"));
        Assert.Contains("Did you mean 'Trim'", names.DidYouMean("Trimm"), StringComparison.Ordinal);
        Assert.Equal(string.Empty, names.DidYouMean("Completely"));
        Assert.Equal("ToLowerCase", names.Nearest("tolowercase").First());
    }
}
