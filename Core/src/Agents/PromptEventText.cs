namespace Markwardt.AutoSystem;

/// <summary>Turns what the agent does into short lines for people.</summary>
public static class PromptEventText
{
    /// <summary>Describes a tool call: the shell command for the shell tool, otherwise the tool's name and input.</summary>
    /// <param name="call">The call.</param>
    public static string Describe(PromptToolCallEvent call)
    {
        string input = call.Input.Length > 300 ? call.Input[..300] + "..." : call.Input;
        return call.Name == "shell" && TryGetCommand(call.Input) is string command ? "$ " + command : $"{call.Name} {input}";
    }

    /// <summary>Gives a one line account of an event for the install log, or null for events that are not worth a line.</summary>
    /// <param name="promptEvent">The event.</param>
    public static string? Summarize(PromptEvent promptEvent)
    {
        string? text = promptEvent switch
        {
            PromptToolCallEvent { Name: "StructuredOutput" } => null,
            PromptToolCallEvent call => Describe(call),
            PromptMessageEvent message => message.Text.Trim(),
            _ => null,
        };
        if (string.IsNullOrWhiteSpace(text) || text.StartsWith('{'))
        {
            return null;
        }

        string line = text.ReplaceLineEndings(" ");
        return line.Length > 180 ? line[..180] + "..." : line;
    }

    private static string? TryGetCommand(string json)
    {
        try
        {
            return JsonNode.Parse(json)?["command"]?.GetValue<string>();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
