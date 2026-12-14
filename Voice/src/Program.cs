namespace Markwardt.AutoSystem.Voice;

/// <summary>The entry point of <c>auto-voice</c>.</summary>
internal static class Program
{
    private static async Task<int> Main(string[] arguments)
    {
        string data = Environment.GetEnvironmentVariable("AUTOSYS_DATA") ?? "/var/lib/auto-system";
        VoiceCommand command = new(new Recorder(), new Recording(), new SpeechModel(Path.Combine(data, "voice")), new Transcriber());
        return await command.Run(arguments, Console.In, Console.Out, Console.Error);
    }
}
