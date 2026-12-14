namespace Markwardt.AutoSystem.Remote;

/// <summary>Which phones may reach the computer. A phone is let in once with a short code shown on the computer and keeps a long token after that.</summary>
internal interface IPairing
{
    /// <summary>Makes a code that pairs one device within ten minutes.</summary>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>Eight digits.</returns>
    Task<string> Start(CancellationToken cancellation = default);

    /// <summary>Pairs a device that gives the code. Five wrong codes void it.</summary>
    /// <param name="code">What the device sent.</param>
    /// <param name="name">What the device calls itself.</param>
    /// <param name="cancellation">Cancels the write.</param>
    /// <returns>The device's token, or null when the code is wrong or no longer valid.</returns>
    Task<string?> Pair(string code, string name, CancellationToken cancellation = default);

    /// <summary>Tells whether a token belongs to a paired device.</summary>
    /// <param name="token">The token of a request.</param>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>True when the device is paired.</returns>
    Task<bool> Allows(string token, CancellationToken cancellation = default);

    /// <summary>Gets the names of the paired devices.</summary>
    /// <param name="cancellation">Cancels the read.</param>
    /// <returns>The names, oldest first.</returns>
    Task<IReadOnlyList<string>> Devices(CancellationToken cancellation = default);

    /// <summary>Unpairs every device and voids a pending code.</summary>
    /// <param name="cancellation">Cancels the write.</param>
    Task Clear(CancellationToken cancellation = default);
}

/// <inheritdoc />
/// <param name="file">Where the hashes of the code and the tokens are kept. A file that cannot be understood lets nobody in.</param>
/// <param name="time">The clock a code expires by.</param>
internal sealed class Pairing(string file, TimeProvider time) : IPairing
{
    // The commands run in other processes than the server, so changes are locked through the file.
    private readonly JsonFileStore<PairingData> store = new(file);

    /// <inheritdoc />
    public async Task<string> Start(CancellationToken cancellation = default)
    {
        string code = RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
        await store.Update(data =>
        {
            data.Code = Hash(code);
            data.Expires = time.GetUtcNow().AddMinutes(10).ToUnixTimeSeconds();
            data.Failures = 0;
            return true;
        }, cancellation);
        return code;
    }

    /// <inheritdoc />
    public async Task<string?> Pair(string code, string name, CancellationToken cancellation = default)
    {
        // Anyone on the network can ask, so without a pending code nothing is touched.
        if (!Pending(await store.Load(cancellation)))
        {
            return null;
        }

        string? token = null;
        await store.Update(data =>
        {
            if (!Pending(data))
            {
                return false;
            }

            if (!Same(data.Code!, Hash(code.Trim())))
            {
                if (++data.Failures >= 5)
                {
                    data.Code = null;
                }

                return true;
            }

            token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            data.Code = null;
            data.Devices.Add(new() { Name = name.Length > 60 ? name[..60] : name, Hash = Hash(token) });
            return true;
        }, cancellation);
        return token;
    }

    /// <inheritdoc />
    public async Task<bool> Allows(string token, CancellationToken cancellation = default)
    {
        string hash = Hash(token);
        return (await store.Load(cancellation)).Devices.Any(device => Same(device.Hash, hash));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> Devices(CancellationToken cancellation = default)
        => [.. (await store.Load(cancellation)).Devices.Select(device => device.Name)];

    /// <inheritdoc />
    public async Task Clear(CancellationToken cancellation = default)
        => await store.Update(data =>
            {
                bool changed = data.Code is not null || data.Devices.Count > 0;
                data.Code = null;
                data.Devices.Clear();
                return changed;
            }, cancellation);

    private bool Pending(PairingData data)
        => data.Code is not null && data.Expires >= time.GetUtcNow().ToUnixTimeSeconds();

    private string Hash(string value)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private bool Same(string one, string other)
        => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(one), Encoding.ASCII.GetBytes(other));
}
