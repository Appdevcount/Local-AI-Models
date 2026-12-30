namespace LocalAgents;

/// <summary>Picks the agent for a mode name.</summary>
public static class Agents
{
    public static readonly string[] Modes = ["tools", "json", "framework"];

    public static async Task<string> AskAsync(
        string mode, Settings settings, Tools tools, string question, ToolLog log)
    {
        using var http = Settings.NewHttpClient();
        return mode switch
        {
            "tools" => await new HandWrittenAgent(http, settings, tools, log).RunWithToolsAsync(question),
            "json" => await new HandWrittenAgent(http, settings, tools, log).RunWithJsonAsync(question),
            "framework" => await new FrameworkAgent(http, settings, tools, log).RunAsync(question),
            _ => throw new ArgumentException($"unknown mode {mode}"),
        };
    }
}
