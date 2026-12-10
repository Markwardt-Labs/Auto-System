namespace Markwardt.AutoSystem.Rescue;

/// <summary>Gets the computer online, which every agent but a local one needs.</summary>
internal interface INetworkMenu
{
    /// <summary>Shows the connections until the user leaves.</summary>
    /// <param name="cancellation">Cancels the menu.</param>
    Task Show(CancellationToken cancellation = default);
}

/// <inheritdoc />
internal sealed class NetworkMenu(IRescueConsole console, INetworkManager network) : INetworkMenu
{
    /// <inheritdoc />
    public async Task Show(CancellationToken cancellation = default)
    {
        while (true)
        {
            console.WriteLine();
            console.WriteLine(await network.IsOnline(cancellation) ? "The computer is online." : "The computer is offline.");
            IReadOnlyList<NetworkDevice> devices = [.. (await network.Devices(cancellation)).Where(device => device.Type is "ethernet" or "wifi")];
            foreach (NetworkDevice device in devices)
            {
                console.WriteLine($"  {device.Name.ForScreen}  {device.Type}  {device.State.ForScreen}");
            }

            string? choice = (await console.ReadLine("w = Wi-Fi networks, c = connect a wired device, Enter = back: ", false, cancellation))?.Trim();
            if (choice == "w")
            {
                await Wifi(cancellation);
            }
            else if (choice == "c")
            {
                NetworkDevice? wired = devices.FirstOrDefault(device => device.Type == "ethernet");
                console.WriteLine(wired is null ? "There is no wired device." : await network.ConnectDevice(wired.Name, cancellation) ? "Connected." : "That did not work. Is the cable in?");
            }
            else if (string.IsNullOrEmpty(choice))
            {
                return;
            }
        }
    }

    private async Task Wifi(CancellationToken cancellation = default)
    {
        console.WriteLine("Looking for networks...");
        IReadOnlyList<WifiNetwork> found = [.. (await network.Scan(cancellation)).Take(20)];
        if (found.Count == 0)
        {
            console.WriteLine("No Wi-Fi networks were found.");
            return;
        }

        for (int i = 0; i < found.Count; i++)
        {
            console.WriteLine($"  {i + 1}. {found[i].Ssid.ForScreen}  {found[i].Signal}%{(found[i].Secured ? "  secured" : "")}{(found[i].InUse ? "  (connected)" : "")}");
        }

        if (!int.TryParse(await console.ReadLine("Number of the network (Enter = back): ", false, cancellation), out int number) || number < 1 || number > found.Count)
        {
            return;
        }

        WifiNetwork chosen = found[number - 1];
        string? password = null;
        if (chosen.Secured)
        {
            password = await console.ReadLine("Wi-Fi password (empty to use a saved one): ", true, cancellation);
            if (password is null)
            {
                return;
            }
        }

        console.WriteLine("Connecting...");
        console.WriteLine(await network.ConnectWifi(chosen.Ssid, password, cancellation) ? "Connected." : "That did not work. Check the password.");
    }
}
