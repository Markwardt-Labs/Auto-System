namespace Markwardt.AutoSystem;

/// <summary>Starts sign-ins.</summary>
public interface ISignInService
{
    /// <summary>Starts the agent's login and opens its page in the browser as soon as the address is known.</summary>
    /// <param name="agent">The agent to sign in to.</param>
    ISignInSession Begin(IAgentProvider agent);
}

/// <inheritdoc />
public sealed class SignInService(IBrowserProvisioner provisioner, IBrowserLauncher browser, ICompositorClient compositor, Func<ISignInCodeReceiver?> startReceiver) : ISignInService
{
    /// <inheritdoc />
    public ISignInSession Begin(IAgentProvider agent)
        => new Session(agent.BeginLogin(), provisioner, browser, compositor, startReceiver());

    private sealed class Session : ISignInSession
    {
        private readonly IAgentLogin login;
        private readonly IBrowserProvisioner provisioner;
        private readonly IBrowserLauncher browser;
        private readonly ICompositorClient compositor;
        private readonly ISignInCodeReceiver? receiver;
        private readonly CancellationTokenSource stop = new();
        private readonly Lock gate = new();
        private LaunchedApp? app;
        private bool closedByUser;

        public Session(IAgentLogin login, IBrowserProvisioner provisioner, IBrowserLauncher browser, ICompositorClient compositor, ISignInCodeReceiver? receiver)
        {
            this.login = login;
            this.provisioner = provisioner;
            this.browser = browser;
            this.compositor = compositor;
            this.receiver = receiver;
            Status = "Preparing the sign-in page...";
            login.Updated += OnLoginUpdated;
            if (receiver is not null)
            {
                _ = Task.Run(() => ForwardCode(receiver));
            }

            Completion = Task.Run(Finish);
            _ = Task.Run(OpenWhenReady);
        }

        public event Action? Changed;

        public string? Url => login.Url;

        public string Output => login.Output;

        public string Status { get; private set; }

        public bool IsAutomatic => receiver is not null;

        public Task<bool> Completion { get; }

        public async Task OpenBrowser(CancellationToken cancellation = default)
        {
            await CloseBrowser(cancellation);
            Open();
        }

        public void SubmitCode(string code)
            => login.SubmitCode(code);

        public async ValueTask DisposeAsync()
        {
            await stop.CancelAsync();
            login.Updated -= OnLoginUpdated;
            await login.DisposeAsync();
            await CloseBrowser();
            if (receiver is not null)
            {
                await receiver.DisposeAsync();
            }

            stop.Dispose();
        }

        private void OnLoginUpdated()
        {
            Changed?.Invoke();
            Open();
        }

        private void Open()
        {
            if (login.Url is not string url || !provisioner.IsInstalled)
            {
                return;
            }

            lock (gate)
            {
                if (app is not null)
                {
                    return;
                }

                closedByUser = false;
                try
                {
                    app = browser.OpenIsolated(url);
                }
                catch (Exception exception)
                {
                    Status = $"The browser could not be opened: {exception.Message}";
                    Changed?.Invoke();
                    return;
                }

                Status = receiver is null
                    ? "Sign in in the browser window. When it shows a code, close the window and enter the code here."
                    : "Sign in in the browser window. This page continues by itself; close the window to cancel.";
                LaunchedApp opened = app;
                _ = Task.Run(() => WatchWindow(opened));
            }

            Changed?.Invoke();
        }

        private async Task OpenWhenReady()
        {
            try
            {
                while (true)
                {
                    await Task.Delay(1000, stop.Token);
                    bool wanted;
                    lock (gate)
                    {
                        wanted = app is null && !closedByUser;
                    }

                    if (wanted)
                    {
                        Open();
                    }

                    lock (gate)
                    {
                        if (app is not null || closedByUser)
                        {
                            return;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task WatchWindow(LaunchedApp opened)
        {
            try
            {
                while (true)
                {
                    await Task.Delay(500, stop.Token);
                    lock (gate)
                    {
                        if (app?.Id != opened.Id)
                        {
                            return;
                        }

                        if (browser.IsOpen(opened))
                        {
                            continue;
                        }

                        app = null;
                        closedByUser = true;
                    }

                    Status = "The sign-in window was closed. Open it again or start over.";
                    Changed?.Invoke();
                    await ShowControlScreen();
                    return;
                }
            }
            catch (OperationCanceledException)
            {
            }
        }

        private async Task ForwardCode(ISignInCodeReceiver codes)
        {
            string code;
            try
            {
                code = await codes.Code.WaitAsync(stop.Token);
            }
            catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }

            Status = "The sign-in code was received. Finishing...";
            Changed?.Invoke();
            login.SubmitCode(code);
            await ShowControlScreen();
        }

        private async Task<bool> Finish()
        {
            bool finished = await login.Completion;
            await CloseBrowser();
            await ShowControlScreen();
            Status = finished ? "Signed in." : string.Empty;
            Changed?.Invoke();
            return finished;
        }

        private async Task CloseBrowser(CancellationToken cancellation = default)
        {
            LaunchedApp? old;
            lock (gate)
            {
                old = app;
                app = null;
            }

            if (old is not null)
            {
                try
                {
                    await browser.Close(old, cancellation);
                }
                catch (Exception exception) when (exception is InvalidOperationException or IOException)
                {
                }
            }
        }

        private async Task ShowControlScreen()
        {
            try
            {
                await compositor.SetMode(DesktopMode.Control);
            }
            catch (Exception exception) when (exception is CompositorException or IOException or InvalidOperationException)
            {
            }
        }
    }
}
