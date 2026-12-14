namespace Markwardt.AutoSystem.Remote;

/// <summary>The entry point of <c>auto-remote</c>: access to the agents from a phone on the same network.</summary>
internal static class Program
{
    private static async Task<int> Main(string[] arguments)
    {
        AutoSystemPaths paths = AutoSystemPaths.FromEnvironment();
        string folder = Path.Combine(paths.DataDirectory, "remote");
        Pairing pairing = new(Path.Combine(folder, "devices.json"), TimeProvider.System);
        CertificateStore certificates = new(Path.Combine(folder, "certificate.pfx"));
        string notify = Path.Combine(folder, "notify");
        int port = int.TryParse(Environment.GetEnvironmentVariable("AUTOSYS_REMOTE_PORT"), out int named) ? named : 8443;
        switch (arguments)
        {
            case ["serve"]:
                return await Serve(pairing, certificates, notify, port);
            case ["pair"]:
                Console.WriteLine($"Code: {await pairing.Start()}");
                foreach (string address in Addresses())
                {
                    Console.WriteLine($"Open: https://{address}:{port}/");
                }

                Console.WriteLine($"The browser warns once about the certificate; its SHA-256 fingerprint is {certificates.Fingerprint()}");
                return 0;
            case ["unpair"]:
                await pairing.Clear();
                Console.WriteLine("No device is paired any more.");
                return 0;
            case ["status"]:
                IReadOnlyList<string> devices = await pairing.Devices();
                Console.WriteLine(devices.Count == 0 ? "No device is paired." : "Paired: " + string.Join(", ", devices));
                return 0;
            case ["notify", "off"]:
                File.Delete(notify);
                return 0;
            case ["notify", string address] when Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme is "http" or "https":
                Directory.CreateDirectory(folder);
                await File.WriteAllTextAsync(notify, address);
                return 0;
            default:
                Console.Error.WriteLine("usage: auto-remote serve | pair | unpair | status | notify <https address>|off");
                return 2;
        }
    }

    private static async Task<int> Serve(Pairing pairing, CertificateStore certificates, string notify, int port)
    {
        string socket = Environment.GetEnvironmentVariable(AgentProtocol.SocketVariable) is { Length: > 0 } named ? named : AgentProtocol.DefaultSocket;
        await using RemoteAgentService agents = new(socket);
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(20) };
        QuestionNotifier notifier = new(notify, client);
        agents.QuestionsChanged += questions => _ = Tell(notifier, questions);
        using CancellationTokenSource stop = new();
        using System.Runtime.InteropServices.PosixSignalRegistration terminate = System.Runtime.InteropServices.PosixSignalRegistration.Create(System.Runtime.InteropServices.PosixSignal.SIGTERM, signal =>
        {
            signal.Cancel = true;
            stop.Cancel();
        });
        _ = Watch(agents, notifier, stop.Token);
        await new RemoteServer(new RemoteApi(pairing, agents), certificates).Serve(IPAddress.Any, port, actual => Console.WriteLine($"auto-remote listening on port {actual}"), stop.Token);
        return 0;
    }

    // Asking once connects to the service, so that its events arrive without a phone having asked for anything.
    private static async Task Watch(IAgentService agents, IQuestionNotifier notifier, CancellationToken cancellation = default)
    {
        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                await notifier.Look(await agents.Questions(cancellation), cancellation);
            }
            catch (Exception exception) when (exception is IOException or SocketException or AgentServiceException or HttpRequestException)
            {
                Console.Error.WriteLine("The questions could not be looked at: " + exception.Message);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await Task.Delay(TimeSpan.FromSeconds(30), cancellation).ContinueWith(_ => { }, TaskScheduler.Default);
        }
    }

    private static async Task Tell(IQuestionNotifier notifier, IReadOnlyList<PendingQuestion> questions)
    {
        try
        {
            await notifier.Look(questions);
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or TaskCanceledException)
        {
            Console.Error.WriteLine("The notification could not be sent: " + exception.Message);
        }
    }

    private static IEnumerable<string> Addresses()
        => NetworkInterface.GetAllNetworkInterfaces()
            .Where(network => network.OperationalStatus == OperationalStatus.Up && network.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(network => network.GetIPProperties().UnicastAddresses)
            .Where(address => address.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(address => address.Address.ToString())
            .DefaultIfEmpty(Environment.MachineName);
}
