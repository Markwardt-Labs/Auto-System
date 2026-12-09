namespace Markwardt.ControlScript.Tests;

public sealed class DesktopRecordsTests
{
    private IReadOnlyList<string> Names(RecordType record)
        => [.. record.Fields.Select(field => field.Name)];

    [Fact]
    public void DesktopWindowHasTheDocumentedFields()
        => Assert.Equal(["Identifier", "Title", "ApplicationName", "ProcessId", "CommandLine", "X", "Y", "Width", "Height", "IsFocused", "IsMinimized", "IsMaximized", "IsOwn"], Names(DesktopRecords.DesktopWindow));

    [Fact]
    public void DesktopWindowIdentifierIsTheKey()
        => Assert.Equal("Identifier", DesktopRecords.DesktopWindow.KeyField!.Name);

    [Fact]
    public void CommandLineAndIsOwnHaveDefaults()
    {
        RecordValue window = DesktopRecords.DesktopWindow.Create([], [new("Identifier", new StringValue("a")), new("Title", new StringValue("t")), new("ApplicationName", new StringValue("n")), new("ProcessId", new IntegerValue(1)), new("X", new IntegerValue(0)), new("Y", new IntegerValue(0)), new("Width", new IntegerValue(1)), new("Height", new IntegerValue(1)), new("IsFocused", BooleanValue.False), new("IsMinimized", BooleanValue.False), new("IsMaximized", BooleanValue.False)]);
        Assert.IsType<NullValue>(window.Get("CommandLine"));
        Assert.False(((BooleanValue)window.Get("IsOwn")).Value);
    }

    [Fact]
    public void AMissingRequiredFieldIsAnError()
        => Assert.Throws<ScriptException>(() => DesktopRecords.DesktopWindow.Create([], [new("Identifier", new StringValue("a"))]));

    [Fact]
    public void DisplayInformationHasTheDocumentedFields()
        => Assert.Equal(["Name", "X", "Y", "Width", "Height", "Scale", "IsPrimary"], Names(DesktopRecords.DisplayInformation));

    [Fact]
    public void ApplicationInformationHasTheDocumentedFields()
        => Assert.Equal(["Identifier", "Name", "Description", "Icon"], Names(DesktopRecords.ApplicationInformation));

    [Fact]
    public void PointHasXAndY()
        => Assert.Equal(["X", "Y"], Names(DesktopRecords.Point));

    [Fact]
    public void DbusRecordsHaveTheDocumentedFields()
    {
        Assert.Equal(["Sender", "ObjectPath", "Interface", "Member", "Arguments"], Names(DesktopRecords.DbusSignal));
        Assert.Equal(["Name", "Signature"], Names(DesktopRecords.DbusMember));
        Assert.Equal(["Name", "Methods", "Properties", "Signals"], Names(DesktopRecords.DbusInterface));
    }

    [Fact]
    public void AllListsEveryRecord()
        => Assert.Equal(7, DesktopRecords.All.Count);

    [Fact]
    public void RecordsAreUsableAsTypesInTheRegistry()
    {
        IBuiltinRegistry registry = new IBuiltinRegistry.Factory().Create();
        foreach (RecordType record in DesktopRecords.All)
        {
            registry.Register(record);
        }

        Assert.NotNull(registry.FindRecord("DesktopWindow"));
        Assert.NotNull(registry.FindRecord("Point"));
    }
}
