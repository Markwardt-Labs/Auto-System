namespace Markwardt.ControlScript;

/// <summary>
/// Where UI errors go: failed handlers and bindings. The instance's <c>on Error</c> hook and log hang on the scheduler's failure event, which the default sink feeds.
/// </summary>
internal interface IUiErrorSink
{
    /// <summary>
    /// Reports an error that no handler caught.
    /// </summary>
    /// <param name="source">What failed, such as the handler or binding name.</param>
    /// <param name="error">The error.</param>
    /// <param name="window">The window that owns the failing node, which shows the error, or <see langword="null" />.</param>
    void Report(string source, Exception error, IWindowInstance? window = null);
}

/// <summary>
/// The default sink: records the error on the owning window and raises it as a failure of the instance's scheduler.
/// </summary>
/// <param name="scheduler">The scheduler of the instance.</param>
internal sealed class UiErrorSink(IInstanceScheduler scheduler) : IUiErrorSink
{
    /// <inheritdoc />
    public void Report(string source, Exception error, IWindowInstance? window = null)
    {
        window?.RecordError(source, error);
        scheduler.ReportFailure(source, error);
    }
}
