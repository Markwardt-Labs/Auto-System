namespace Markwardt.AutoSystem;

/// <summary>Talks to the Ollama server that runs the local models.</summary>
public interface IOllama
{
    /// <summary>Tells whether the model server answers.</summary>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> IsRunning(CancellationToken cancellation = default);

    /// <summary>Tells whether a model is already downloaded; false also when the server does not answer.</summary>
    /// <param name="model">The model name with its tag, such as gemma4:e4b.</param>
    /// <param name="cancellation">Cancels the call.</param>
    Task<bool> HasModel(string model, CancellationToken cancellation = default);

    /// <summary>Downloads a model, reporting how far it is.</summary>
    /// <param name="model">The model name with its tag.</param>
    /// <param name="progress">Receives a fraction from 0 to 1 as the download advances.</param>
    /// <param name="cancellation">Cancels the download.</param>
    /// <exception cref="InvalidOperationException">The server refused or failed the download.</exception>
    Task Pull(string model, Action<double> progress, CancellationToken cancellation = default);
}

/// <inheritdoc />
public sealed class Ollama(HttpClient http, string baseUrl = "http://127.0.0.1:11434") : IOllama
{
    private readonly string root = baseUrl.TrimEnd('/');

    /// <inheritdoc />
    public async Task<bool> IsRunning(CancellationToken cancellation = default)
    {
        try
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            limit.CancelAfter(TimeSpan.FromSeconds(3));
            using HttpResponseMessage response = await http.GetAsync($"{root}/api/version", limit.Token);
            return response.IsSuccessStatusCode;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException)
        {
            if (cancellation.IsCancellationRequested)
            {
                throw;
            }

            return false;
        }
    }

    /// <inheritdoc />
    public async Task<bool> HasModel(string model, CancellationToken cancellation = default)
    {
        try
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            limit.CancelAfter(TimeSpan.FromSeconds(5));
            using HttpResponseMessage response = await http.GetAsync($"{root}/api/tags", limit.Token);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            JsonNode? tags = JsonNode.Parse(await response.Content.ReadAsStringAsync(limit.Token));
            return (tags?["models"]?.AsArray() ?? []).Any(entry => string.Equals(entry?["name"]?.GetValue<string>(), model, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or TaskCanceledException)
        {
            if (cancellation.IsCancellationRequested)
            {
                throw;
            }

            return false;
        }
    }

    /// <inheritdoc />
    public async Task Pull(string model, Action<double> progress, CancellationToken cancellation = default)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, $"{root}/api/pull")
        {
            Content = new StringContent(new JsonObject { ["model"] = model, ["stream"] = true }.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"The model server refused the download ({(int)response.StatusCode}).");
        }

        Dictionary<string, (long Total, long Completed)> layers = [];
        using StreamReader reader = new(await response.Content.ReadAsStreamAsync(cancellation));
        string? line;
        while ((line = await reader.ReadLineAsync(cancellation)) is not null)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            JsonNode? entry = JsonNode.Parse(line);
            if (entry?["error"]?.GetValue<string>() is string error)
            {
                throw new InvalidOperationException(error);
            }

            if (entry?["digest"]?.GetValue<string>() is string digest && entry["total"]?.GetValue<long>() is long total && total > 0)
            {
                layers[digest] = (total, entry["completed"]?.GetValue<long>() ?? 0);
                progress(layers.Values.Sum(l => l.Completed) / (double)layers.Values.Sum(l => l.Total));
            }
        }

        progress(1);
    }
}
