namespace Markwardt.ControlScript;

/// <summary>
/// The host of a registry that describes <c>Automation</c> without a run behind it, such as the one <c>ctrl docs</c> prints from: every function reports that it works only in tests.
/// </summary>
internal sealed class DisabledAutomationHost : IAutomationHost
{
    /// <inheritdoc />
    public bool IsTest => false;

    /// <inheritdoc />
    public IUiAutomation Ui => throw NotATest();

    /// <inheritdoc />
    public ITimeAutomation Time => throw NotATest();

    /// <inheritdoc />
    public IStubService Stubs => throw NotATest();

    /// <inheritdoc />
    public ITestSession Session => throw NotATest();

    private ScriptException NotATest()
        => ScriptException.UnsupportedError("Automation works only in test entities run by ctrl test");
}
