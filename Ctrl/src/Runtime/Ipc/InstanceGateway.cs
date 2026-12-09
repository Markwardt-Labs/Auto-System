namespace Markwardt.ControlScript;

/// <summary>
/// Everything the protocol asks of the instance layer, in terms the protocol methods need.
/// </summary>
internal interface IInstanceGateway
{
    /// <summary>
    /// Starts a file as an instance, after analysis and the trust check.
    /// </summary>
    /// <param name="request">The request.</param>
    /// <param name="cancellation">A token cancelling the call, and the wait when the request waits.</param>
    /// <returns>The outcome.</returns>
    ValueTask<RunOutcome> Run(RunRequest request, CancellationToken cancellation = default);

    /// <summary>
    /// Lists the instances.
    /// </summary>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The instances.</returns>
    ValueTask<IReadOnlyList<InstanceInfo>> List(CancellationToken cancellation = default);

    /// <summary>
    /// Stops the instances matching an id, a name or a file, or every instance.
    /// </summary>
    /// <param name="target">The id, name or file, or null with <paramref name="all" />.</param>
    /// <param name="all">Whether to stop every instance.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The ids that were stopped.</returns>
    /// <exception cref="ScriptException">Nothing matches the target (<c>NotFoundError</c>).</exception>
    ValueTask<IReadOnlyList<string>> Stop(string? target, bool all, CancellationToken cancellation = default);

    /// <summary>
    /// Forces a reload of an instance from disk.
    /// </summary>
    /// <param name="target">The id, name or file.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The reload report as JSON.</returns>
    ValueTask<JsonNode> Reload(string target, CancellationToken cancellation = default);

    /// <summary>
    /// Evaluates code in an instance or in a throwaway instance.
    /// </summary>
    /// <param name="code">The expression or statements.</param>
    /// <param name="instance">The instance id or name, or null.</param>
    /// <param name="allow">Permission names requested for a throwaway instance.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The value as JSON.</returns>
    ValueTask<JsonNode?> Eval(string code, string? instance, IReadOnlyList<string> allow, CancellationToken cancellation = default);

    /// <summary>
    /// Calls a public function of an instance, or of a throwaway instance of a file.
    /// </summary>
    /// <param name="target">The instance id or name, or a file.</param>
    /// <param name="function">The function name.</param>
    /// <param name="arguments">The arguments as JSON.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The value as JSON.</returns>
    ValueTask<JsonNode?> Call(string target, string function, IReadOnlyList<JsonNode?> arguments, CancellationToken cancellation = default);

    /// <summary>
    /// Describes the live windows of an instance and optionally its states.
    /// </summary>
    /// <param name="target">The instance id or name.</param>
    /// <param name="window">A window name, or null for all.</param>
    /// <param name="state">Whether to add the states, timers and services.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The outline text.</returns>
    ValueTask<string> Inspect(string target, string? window, bool state, CancellationToken cancellation = default);

    /// <summary>
    /// Renders a window to a PNG file.
    /// </summary>
    /// <param name="target">The instance id or name.</param>
    /// <param name="window">A window name, or null for the current window.</param>
    /// <param name="path">The output path, or null to choose one.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The path of the PNG.</returns>
    ValueTask<string> Screenshot(string target, string? window, string? path, CancellationToken cancellation = default);

    /// <summary>
    /// Sends synthetic input to an instance and reports which outline lines changed.
    /// </summary>
    /// <param name="request">The input.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The changed outline lines.</returns>
    ValueTask<IReadOnlyList<string>> Input(InputRequest request, CancellationToken cancellation = default);

    /// <summary>
    /// Reads the last log entries of an instance.
    /// </summary>
    /// <param name="target">The instance id or name.</param>
    /// <param name="count">How many entries.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The entries, oldest first.</returns>
    ValueTask<IReadOnlyList<LogEntry>> ReadLogs(string target, int count, CancellationToken cancellation = default);

    /// <summary>
    /// Subscribes to log entries and status changes of an instance.
    /// </summary>
    /// <param name="target">The instance id or name.</param>
    /// <param name="onLog">Called for each new entry.</param>
    /// <param name="onStatus">Called when the instance status changes.</param>
    /// <returns>A handle that ends the subscription when disposed.</returns>
    IDisposable SubscribeLogs(string target, Action<LogEntry> onLog, Action<InstanceInfo> onStatus);

    /// <summary>
    /// Runs the <c>test</c> entities of a file, each in a fresh headless instance.
    /// </summary>
    /// <param name="request">What to run: the file, the name filter, whether tests may reach the machine, and the timeouts.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The report with one outcome per test.</returns>
    ValueTask<TestReport> Test(TestRunRequest request, CancellationToken cancellation = default);

    /// <summary>
    /// Handles a trust request or query.
    /// </summary>
    /// <param name="action">One of <c>list</c>, <c>request</c> or <c>remove</c>.</param>
    /// <param name="path">The file or folder, for <c>request</c> and <c>remove</c>.</param>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>The outcome as JSON.</returns>
    ValueTask<JsonNode> Trust(string action, string? path, CancellationToken cancellation = default);

    /// <summary>
    /// Stops every instance, for shutdown.
    /// </summary>
    /// <param name="cancellation">A token cancelling the call.</param>
    /// <returns>A task that completes when every instance has stopped.</returns>
    ValueTask StopAll(CancellationToken cancellation = default);
}
