namespace Markwardt.ControlScript.Tests;

public sealed class IpcMethodTableTests
{
    private ValueTask<JsonNode?> Handler(IpcRequest request, IIpcSession session, CancellationToken cancellation = default)
        => ValueTask.FromResult<JsonNode?>(null);

    [Fact]
    public void FindsARegisteredHandler()
    {
        IpcMethodTable table = new();
        table.Register("a", Handler);

        Assert.NotNull(table.Find("a"));
    }

    [Fact]
    public void UnknownMethodIsNull()
        => Assert.Null(new IpcMethodTable().Find("a"));

    [Fact]
    public void MethodNamesAreCaseSensitive()
    {
        IpcMethodTable table = new();
        table.Register("a", Handler);

        Assert.Null(table.Find("A"));
    }

    [Fact]
    public void DuplicateRegistrationThrows()
    {
        IpcMethodTable table = new();
        table.Register("a", Handler);

        Assert.Throws<InvalidOperationException>(() => table.Register("a", Handler));
    }

    [Fact]
    public void MethodsAreSorted()
    {
        IpcMethodTable table = new();
        table.Register("b", Handler);
        table.Register("a", Handler);

        Assert.Equal(["a", "b"], table.Methods);
    }

    [Fact]
    public void GroupsRegisterTheDocumentedMethods()
    {
        IpcMethodTable table = new();
        Mock<IInstanceGateway> gateway = new();
        IIpcEncoder encoder = new IpcEncoder(new DiagnosticRenderer(), new JsonFormat());
        new HelloMethods(new IpcLimits(), "1", "default", false).Register(table);
        new ToolingMethods(new Mock<IToolingServices>().Object, new Mock<IScriptChecker>().Object, encoder).Register(table);
        new InstanceMethods(gateway.Object, new RuntimeLifetime(), encoder).Register(table);
        new LogMethods(gateway.Object, encoder).Register(table);
        new UiMethods(gateway.Object, new UiInputParser()).Register(table);
        new StoreMethods(new Mock<IStoreAdmin>().Object).Register(table);

        string[] documented = ["hello", "run", "check", "outline", "inspect", "screenshot", "input", "test", "store", "storage", "eval", "call", "list", "stop", "reload", "logs.read", "logs.subscribe", "shutdown"];
        Assert.All(documented, method => Assert.Contains(method, table.Methods));
    }
}
