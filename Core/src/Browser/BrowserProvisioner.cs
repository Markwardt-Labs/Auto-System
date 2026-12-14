namespace Markwardt.AutoSystem;

/// <summary>Installs the browser in the background as soon as the machine is online, and keeps trying until it works.</summary>
public interface IBrowserProvisioner
{
    /// <summary>Raised when the status, the log or the error changed.</summary>
    event Action? Changed;

    /// <summary>Gets a value indicating whether the browser is installed and usable.</summary>
    bool IsInstalled { get; }

    /// <summary>Gets a value indicating whether an install is running.</summary>
    bool Working { get; }

    /// <summary>Gets the last failure, or null.</summary>
    string? Error { get; }

    /// <summary>Gets what the installer reported, oldest first.</summary>
    IReadOnlyList<string> Log { get; }

    /// <summary>Starts watching for the network and installing; calling it again does nothing.</summary>
    void Start();

    /// <summary>Checks the network and installs now instead of waiting for the next poll.</summary>
    void CheckNow();

    /// <summary>Starts if needed and completes once the browser is installed, however many attempts that takes.</summary>
    /// <param name="cancellation">Stops waiting.</param>
    Task WhenReady(CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class BrowserProvisioner(IBrowserInstaller installer, INetworkManager network, TimeSpan offlineWait, TimeSpan failureWait) : IBrowserProvisioner
{
    private readonly Lock gate = new();
    private readonly List<string> log = [];
    private readonly SemaphoreSlim nudge = new(0, 1);
    private readonly TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool started;

    /// <inheritdoc />
    public event Action? Changed;

    /// <inheritdoc />
    public bool IsInstalled => !Working && installer.IsInstalled;

    /// <inheritdoc />
    public bool Working { get; private set; }

    /// <inheritdoc />
    public string? Error { get; private set; }

    /// <inheritdoc />
    public IReadOnlyList<string> Log
    {
        get
        {
            lock (gate)
            {
                return [.. log];
            }
        }
    }

    /// <inheritdoc />
    public void Start()
    {
        lock (gate)
        {
            if (started)
            {
                return;
            }

            started = true;
        }

        _ = Task.Run(Run);
    }

    /// <inheritdoc />
    public void CheckNow()
    {
        if (nudge.CurrentCount == 0)
        {
            nudge.Release();
        }
    }

    /// <inheritdoc />
    public async Task WhenReady(CancellationToken cancellation = default)
    {
        Start();
        CheckNow();
        await ready.Task.WaitAsync(cancellation);
    }

    private async Task Run()
    {
        while (!installer.IsInstalled)
        {
            TimeSpan wait = offlineWait;
            if (await network.IsOnline())
            {
                Working = true;
                Error = null;
                Changed?.Invoke();
                try
                {
                    await installer.Install(Append);
                }
                catch (Exception exception) when (exception is HttpRequestException or InvalidOperationException or IOException or TaskCanceledException or System.ComponentModel.Win32Exception)
                {
                    Error = $"The browser could not be installed: {exception.Message}";
                    Append(Error);
                    wait = failureWait;
                }

                Working = false;
                Changed?.Invoke();
            }

            if (!installer.IsInstalled)
            {
                // A waiter that was left behind would swallow the next nudge, so the semaphore does the timing.
                await nudge.WaitAsync(wait);
            }
        }

        ready.TrySetResult();
        Changed?.Invoke();
    }

    private void Append(string line)
    {
        lock (gate)
        {
            log.Add(line);
        }

        Changed?.Invoke();
    }
}
