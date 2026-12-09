namespace Markwardt.ControlScript.Tests;

public sealed class UiErrorSinkTests
{
    private readonly Mock<IInstanceScheduler> scheduler = new();
    private readonly Mock<IWindowInstance> window = new();

    [Fact]
    public void ReportRaisesAFailureOnTheScheduler()
    {
        Exception error = new InvalidOperationException("boom");
        UiErrorSink sink = new(scheduler.Object);

        sink.Report("handler", error);

        scheduler.Verify(mock => mock.ReportFailure("handler", error), Times.Once);
    }

    [Fact]
    public void ReportRecordsTheErrorOnTheOwningWindow()
    {
        Exception error = new InvalidOperationException("boom");
        UiErrorSink sink = new(scheduler.Object);

        sink.Report("binding", error, window.Object);

        window.Verify(mock => mock.RecordError("binding", error), Times.Once);
        scheduler.Verify(mock => mock.ReportFailure("binding", error), Times.Once);
    }

    [Fact]
    public void ReportWithoutAWindowTouchesNoWindow()
    {
        UiErrorSink sink = new(scheduler.Object);

        sink.Report("style", new ScriptException(new ErrorValue(BuiltinEnumerations.ErrorKind.Member("ValueError"), "bad")));

        window.VerifyNoOtherCalls();
    }
}
