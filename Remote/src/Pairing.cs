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
/// <param name="file">Where the hashes of the code and the tokens are kept.</param>
/// <param name="time">The clock a code expires by.</param>
internal sealed class Pairing(string file, TimeProvider time) : IPairing
{
    private readonly SemaphoreSlim gate = new(1, 1);

    /// <inheritdoc />
    public async Task<string> Start(CancellationToken cancellation = default)
    {
        string code = RandomNumberGenerator.GetInt32(0, 100_000_000).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);
        await Change(state =>
        {
            state["code"] = Hash(code);
            state["expires"] = time.GetUtcNow().AddMinutes(10).ToUnixTimeSeconds();
            state["failures"] = 0;
        }, cancellation);
        return code;
    }

    /// <inheritdoc />
    public async Task<string?> Pair(string code, string name, CancellationToken cancellation = default)
    {
        string? token = null;
        await Change(state =>
        {
            if (state["code"]?.GetValue<string>() is not string expected || (state["expires"]?.GetValue<long>() ?? 0) < time.GetUtcNow().ToUnixTimeSeconds())
            {
                return;
            }

            if (!Same(expected, Hash(code.Trim())))
            {
                int failures = (state["failures"]?.GetValue<int>() ?? 0) + 1;
                state["failures"] = failures;
                if (failures >= 5)
                {
                    state.Remove("code");
                }

                return;
            }

            token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
            state.Remove("code");
            Tokens(state).Add(new JsonObject { ["name"] = name.Length > 60 ? name[..60] : name, ["hash"] = Hash(token) });
        }, cancellation);
        return token;
    }

    /// <inheritdoc />
    public async Task<bool> Allows(string token, CancellationToken cancellation = default)
    {
        string hash = Hash(token);
        return Tokens(await Read(cancellation)).Any(device => Same(device!["hash"]!.GetValue<string>(), hash));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> Devices(CancellationToken cancellation = default)
        => [.. Tokens(await Read(cancellation)).Select(device => device!["name"]!.GetValue<string>())];

    /// <inheritdoc />
    public async Task Clear(CancellationToken cancellation = default)
        => await Change(state =>
            {
                state.Remove("code");
                state.Remove("devices");
            }, cancellation);

    private JsonArray Tokens(JsonObject state)
    {
        if (state["devices"] is not JsonArray devices)
        {
            devices = [];
            state["devices"] = devices;
        }

        return devices;
    }

    private string Hash(string value)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private bool Same(string one, string other)
        => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(one), Encoding.ASCII.GetBytes(other));

    // A file that cannot be understood lets nobody in.
    private async Task<JsonObject> Read(CancellationToken cancellation = default)
    {
        try
        {
            return File.Exists(file) ? JsonNode.Parse(await File.ReadAllTextAsync(file, cancellation)) as JsonObject ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private async Task Change(Action<JsonObject> change, CancellationToken cancellation = default)
    {
        await gate.WaitAsync(cancellation);
        try
        {
            JsonObject state = await Read(cancellation);
            change(state);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            string partial = file + $".{Environment.ProcessId}.part";
            await using (FileStream stream = new(partial, new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite }))
            {
                await stream.WriteAsync(Encoding.UTF8.GetBytes(state.ToJsonString()), cancellation);
            }

            File.Move(partial, file, true);
        }
        finally
        {
            gate.Release();
        }
    }
}
