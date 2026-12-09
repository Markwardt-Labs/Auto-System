namespace Markwardt.AutoSystem;

/// <summary>The tools that let the agent start and stop graphical applications.</summary>
public interface IAppTools
{
    /// <summary>Builds the tools for a session.</summary>
    IReadOnlyList<PromptTool> Create();
}

/// <inheritdoc />
public sealed class AppTools(IAppLauncher launcher) : IAppTools
{
    /// <inheritdoc />
    public IReadOnlyList<PromptTool> Create()
        =>
        [
            PromptTool.Create<LaunchAppInput, LaunchedApp>(
                "launch_app",
                "Starts a graphical application as the unprivileged apps user and returns its identifier. Use this for every program that opens a window. To show a folder, launch the file manager: command thunar with the folder as its argument.",
                (input, _) => Task.FromResult(launcher.Launch(input.Name, input.Command, input.Arguments ?? []))),
            PromptTool.Create<ListAppsInput, ListAppsOutput>(
                "list_apps",
                "Lists the applications started with launch_app and whether they still run.",
                (_, _) => Task.FromResult(new ListAppsOutput([.. launcher.List()]))) with
            {
                InputSchema = JsonDocument.Parse("""{"type":"object","properties":{}}""").RootElement.Clone(),
            },
            PromptTool.Create<CloseAppInput, CloseAppOutput>(
                "close_app",
                "Ends an application started with launch_app.",
                async (input, cancellation) => new CloseAppOutput(await launcher.Close(input.Id, cancellation))),
        ];
}
