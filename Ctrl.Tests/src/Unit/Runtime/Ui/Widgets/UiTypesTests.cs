namespace Markwardt.ControlScript.Tests;

public sealed class UiTypesTests
{
    [Fact]
    public void WindowButtonHasTheDocumentedMembers()
        => Assert.Equal(["Minimize", "Maximize", "Close"], UiTypes.WindowButton.Members.Select(member => member.Name));

    [Fact]
    public void ShadowRecordHasXYBlurSpreadColor()
    {
        Assert.Equal("Shadow", UiTypes.Shadow.Name);
        Assert.Equal(["X", "Y", "Blur", "Spread", "Color"], UiTypes.Shadow.Fields.Select(field => field.Name));
    }

    [Fact]
    public void FileFilterRecordHasNameAndPatterns()
        => Assert.Equal(["Name", "Patterns"], UiTypes.FileFilter.Fields.Select(field => field.Name));

    [Fact]
    public void DropdownOptionRecordHasValueAndLabel()
        => Assert.Equal(["Value", "Label"], UiTypes.DropdownOption.Fields.Select(field => field.Name));

    [Fact]
    public void RecordTypesAreRegisteredAsTheirOwnNames()
    {
        Assert.Equal("FileFilter", UiTypes.FileFilter.Name);
        Assert.Equal("DropdownOption", UiTypes.DropdownOption.Name);
    }

    [Fact]
    public void LocalStyleValuesWrapASceneStyle()
    {
        SceneStyle style = new("Primary", null);

        LocalStyleValue value = new(style);

        Assert.Same(style, value.Style);
        Assert.Equal("Style", value.TypeName);
    }
}
