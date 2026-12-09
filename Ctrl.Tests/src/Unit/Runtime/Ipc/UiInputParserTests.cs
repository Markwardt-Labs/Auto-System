namespace Markwardt.ControlScript.Tests;

public sealed class UiInputParserTests
{
    private readonly UiInputParser parser = new();

    [Theory]
    [InlineData("click", "Click")]
    [InlineData("doubleclick", "DoubleClick")]
    [InlineData("rightclick", "RightClick")]
    [InlineData("hover", "Hover")]
    [InlineData("CLICK", "Click")]
    public void PointerActionsTakeOneTarget(string action, string kind)
    {
        UiInputAction parsed = parser.Parse(action, ["SaveButton"]);

        Assert.Equal(Enum.Parse<UiInputKind>(kind), parsed.Kind);
        Assert.Equal("SaveButton", parsed.Target);
    }

    [Theory]
    [InlineData("click")]
    [InlineData("hover")]
    [InlineData("doubleclick")]
    public void PointerActionsWithoutTargetFail(string action)
    {
        IpcException failure = Assert.Throws<IpcException>(() => parser.Parse(action, []));

        Assert.Equal(IpcErrorCode.InvalidParams, failure.Code);
    }

    [Fact]
    public void PointerActionsWithExtraArgumentsFail()
        => Assert.Throws<IpcException>(() => parser.Parse("click", ["a", "b"]));

    [Fact]
    public void ParsesType()
    {
        UiInputAction parsed = parser.Parse("type", ["NameInput", "hello world"]);

        Assert.Equal(UiInputKind.Type, parsed.Kind);
        Assert.Equal("NameInput", parsed.Target);
        Assert.Equal("hello world", parsed.Text);
    }

    [Fact]
    public void TypeNeedsTwoArguments()
        => Assert.Throws<IpcException>(() => parser.Parse("type", ["NameInput"]));

    [Fact]
    public void ParsesKeyWithoutModifiers()
    {
        UiInputAction parsed = parser.Parse("key", ["Enter"]);

        Assert.Equal(UiInputKind.Key, parsed.Kind);
        Assert.Equal(Key.Enter, parsed.Key);
        Assert.Equal(ModifierKey.None, parsed.Modifiers);
    }

    [Fact]
    public void ParsesKeyWithModifiers()
    {
        UiInputAction parsed = parser.Parse("key", ["S", "Control", "Shift"]);

        Assert.Equal(Key.S, parsed.Key);
        Assert.Equal(ModifierKey.Control | ModifierKey.Shift, parsed.Modifiers);
    }

    [Theory]
    [InlineData("ctrl", "Control")]
    [InlineData("alt", "Alternate")]
    [InlineData("super", "Super")]
    [InlineData("shift", "Shift")]
    public void AcceptsModifierAliases(string word, string expected)
        => Assert.Equal(Enum.Parse<ModifierKey>(expected), parser.Parse("key", ["A", word]).Modifiers);

    [Fact]
    public void KeyIsCaseInsensitive()
        => Assert.Equal(Key.Enter, parser.Parse("key", ["enter"]).Key);

    [Theory]
    [InlineData("NotAKey")]
    [InlineData("999")]
    public void UnknownKeyFails(string key)
        => Assert.Throws<IpcException>(() => parser.Parse("key", [key]));

    [Fact]
    public void UnknownModifierFails()
    {
        IpcException failure = Assert.Throws<IpcException>(() => parser.Parse("key", ["A", "Hyper"]));

        Assert.Contains("Hyper", failure.Message);
    }

    [Fact]
    public void NoneIsNotAModifierWord()
        => Assert.Throws<IpcException>(() => parser.Parse("key", ["A", "None"]));

    [Fact]
    public void KeyNeedsAKey()
        => Assert.Throws<IpcException>(() => parser.Parse("key", []));

    [Fact]
    public void ParsesScroll()
    {
        UiInputAction parsed = parser.Parse("scroll", ["List", "0", "-3.5"]);

        Assert.Equal(UiInputKind.Scroll, parsed.Kind);
        Assert.Equal(0, parsed.DeltaX);
        Assert.Equal(-3.5, parsed.DeltaY);
    }

    [Fact]
    public void ScrollWithBadNumberFails()
        => Assert.Throws<IpcException>(() => parser.Parse("scroll", ["List", "a", "1"]));

    [Fact]
    public void ParsesSelect()
    {
        UiInputAction parsed = parser.Parse("select", ["Pages", "Overview"]);

        Assert.Equal(UiInputKind.Select, parsed.Kind);
        Assert.Equal("Overview", parsed.Text);
    }

    [Theory]
    [InlineData("true", "true")]
    [InlineData("50", "50")]
    [InlineData("\"text\"", "text")]
    [InlineData("1.5", "1.5")]
    public void ParsesSetValuesAsJson(string json, string expected)
    {
        UiInputAction parsed = parser.Parse("set", ["Volume", json]);

        Assert.Equal(UiInputKind.SetValue, parsed.Kind);
        Assert.Equal(expected, parsed.Text);
    }

    [Fact]
    public void SetWithInvalidJsonFails()
    {
        IpcException failure = Assert.Throws<IpcException>(() => parser.Parse("set", ["Volume", "{bad"]));

        Assert.Contains("not valid JSON", failure.Message);
    }

    [Fact]
    public void UnknownActionListsTheActions()
    {
        IpcException failure = Assert.Throws<IpcException>(() => parser.Parse("poke", ["a"]));

        Assert.Contains("click", failure.Message);
        Assert.Contains("poke", failure.Message);
    }
}
