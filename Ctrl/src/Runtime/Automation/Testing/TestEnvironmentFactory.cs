namespace Markwardt.ControlScript;

/// <summary>
/// Creates the sandbox of a test: a private instance manager and a fresh started instance of the file.
/// </summary>
internal interface ITestEnvironmentFactory
{
    /// <summary>
    /// Creates a sandbox and starts the file in it with <c>on Prepare</c> and <c>on Start</c> handlers run.
    /// </summary>
    /// <param name="request">What is tested.</param>
    /// <param name="cancellation">Cancels the start.</param>
    /// <returns>The sandbox, which the caller disposes.</returns>
    /// <exception cref="InstanceStartException">The file is missing, has errors or failed to start; nothing is left behind.</exception>
    ValueTask<ITestEnvironment> Create(TestRunRequest request, CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="hosts">The window hosts shared by every sandbox, which stay offscreen.</param>
/// <param name="screenshots">The default folder for failure screenshots.</param>
internal sealed class TestEnvironmentFactory(IWindowHostProvider hosts, string screenshots) : ITestEnvironmentFactory
{
    private readonly IPermissionCatalog catalog = new PermissionCatalog();
    private readonly string[] restricted = ["Shell", "Network", "Dbus", "Power", "Compositor", "Agents", "ReadWindows", "ControlWindows", "ControlInput", "CaptureScreen", "GlobalHotkeys", "ClipboardWrite"];

    /// <inheritdoc />
    public async ValueTask<ITestEnvironment> Create(TestRunRequest request, CancellationToken cancellation = default)
    {
        string root = Directory.CreateTempSubdirectory("ctrl-test-").FullName;
        TestRuntimeFolders folders = new(root);
        VirtualClock clock = new();
        InstanceContextRouter router = new();
        HostServices host = new(folders, clock, "test", accessor: router);
        IInstanceManager manager = new IInstanceManager.Factory().Create(new InstanceManagerOptions
        {
            RuntimeName = "test",
            Folders = folders,
            Host = host,
            Router = router,
            Clock = clock,
            Approval = new AutomaticApproval(),
            Hosts = new SharedWindowHostProvider(hosts),
            WatchFiles = false,
        });
        TestSession session = new(clock, request.ScreenshotDirectory ?? screenshots, request.Live, request.VirtualTimeout);
        StartRequest start = new()
        {
            File = request.File,
            Headless = true,
            IsTest = true,
            Test = session,
            StartedBy = "test",
            Detached = true,
            WorkingDirectory = request.WorkingDirectory,
            Allow = request.Live ? catalog.HeadlessDenied : null,
            Ceiling = request.Live ? null : catalog.All.Where(permission => !restricted.Contains(permission)).ToHashSet(StringComparer.Ordinal),
        };
        try
        {
            IInstance instance = await manager.Start(start, cancellation);
            return new TestEnvironment(session, instance, manager, host, root);
        }
        catch
        {
            await manager.DisposeAsync();
            SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(root, true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }

            throw;
        }
    }
}
