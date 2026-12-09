namespace Markwardt.AutoSystem;

/// <summary>A local model the user can run on this computer.</summary>
/// <param name="Family">The model family, such as Gemma 4.</param>
/// <param name="Title">The name shown to the user.</param>
/// <param name="Maker">Who made the model.</param>
/// <param name="Model">The model name with its tag in the Ollama library.</param>
/// <param name="DownloadGigabytes">About how many gigabytes the download is.</param>
/// <param name="MemoryGigabytes">The memory in gigabytes a computer should have for the model to be suggested; it leaves room for the programs the agent starts next to the model.</param>
/// <param name="InstallSeconds">About how many seconds the install takes.</param>
public sealed record LocalModel(string Family, string Title, string Maker, string Model, double DownloadGigabytes, int MemoryGigabytes, int InstallSeconds)
{
    /// <summary>Gets the size of the context window, in tokens, that the model server gives every model.</summary>
    public static int ContextLimit => 32768;

    /// <summary>Gets the family that is offered first and suggested by default.</summary>
    public static string DefaultFamily => "Gemma 4";

    /// <summary>Gets the models offered, the default family first and each family from the smallest model to the largest.</summary>
    public static IReadOnlyList<LocalModel> All { get; } =
    [
        new("Gemma 4", "Gemma 4 E2B", "Google", "gemma4:e2b", 4.6, 8, 420),
        new("Gemma 4", "Gemma 4 E4B", "Google", "gemma4:e4b", 6.6, 12, 600),
        new("Gemma 4", "Gemma 4 12B", "Google", "gemma4:12b", 8.0, 16, 720),
        new("Gemma 4", "Gemma 4 26B", "Google", "gemma4:26b", 18.7, 32, 1500),
        new("Gemma 4", "Gemma 4 31B", "Google", "gemma4:31b", 20.4, 40, 1800),
        new("Qwen 3", "Qwen 3 4B", "Alibaba", "qwen3:4b-instruct", 2.5, 8, 360),
        new("Qwen 2.5", "Qwen 2.5 7B", "Alibaba", "qwen2.5:7b", 4.7, 12, 600),
        new("Qwen 3", "Qwen 3 30B", "Alibaba", "qwen3:30b-a3b-instruct-2507-q4_K_M", 18.6, 32, 1500),
        new("Llama 3.1", "Llama 3.1 8B", "Meta", "llama3.1:8b", 4.9, 12, 600),
        new("Mistral Small 3.2", "Mistral Small 3.2 24B", "Mistral AI", "mistral-small3.2:24b", 15.2, 28, 1200),
        new("gpt-oss", "gpt-oss 20B", "OpenAI", "gpt-oss:20b", 13.8, 24, 1100),
    ];

    /// <summary>Picks the largest model of the default family whose memory suggestion the computer reaches, or the smallest when none does.</summary>
    /// <param name="totalBytes">The computer's memory in bytes; 0 means unknown.</param>
    public static LocalModel Recommend(long totalBytes)
        => All.Where(model => model.Family == DefaultFamily).LastOrDefault(model => totalBytes >= model.MemoryGigabytes * 0.9 * (1L << 30)) ?? All[0];
}
