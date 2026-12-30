using System.Text.Json;

namespace DailyAssistant;

/// <summary>
/// Your settings. They live with your notes in a folder outside this repository,
/// so work details are never committed by accident.
/// </summary>
public sealed class Config
{
    public string Model { get; set; } = "qwen3.5:2b-q4_K_M";

    /// <summary>Name shown in the heading of the weekly update.</summary>
    public string Engagement { get; set; } = "";

    /// <summary>Git repositories whose commits (yours only) feed the standup.</summary>
    public List<string> Repos { get; set; } = [];

    /// <summary>Tech radar keeps a news item only if it mentions one of these.</summary>
    public List<string> Keywords { get; set; } =
    [
        ".NET", "C#", "ASP.NET", "Azure", "agent", "agents", "AI", "Foundry", "MCP", "OpenAI",
        "Bicep", "AKS", "Functions", "Service Bus", "API Management", "security", "architecture",
    ];

    public List<string> Feeds { get; set; } =
    [
        "https://devblogs.microsoft.com/dotnet/feed/",
        "https://devblogs.microsoft.com/agent-framework/feed/",
        "https://devblogs.microsoft.com/foundry/feed/",
        "https://devblogs.microsoft.com/azure-sdk/feed/",
        "https://www.microsoft.com/releasecommunications/api/v2/azure/rss",
        "https://azure.microsoft.com/en-us/blog/feed/",
        "https://github.blog/changelog/feed/",
    ];

    public static string Folder { get; } =
        Environment.GetEnvironmentVariable("DAILY_HOME") is { Length: > 0 } home
            ? home
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".daily-assistant");

    public static string FilePath => Path.Combine(Folder, "config.json");

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Reads config.json, creating it with the defaults the first time.</summary>
    public static Config Load()
    {
        Directory.CreateDirectory(Folder);
        if (File.Exists(FilePath))
            return JsonSerializer.Deserialize<Config>(File.ReadAllText(FilePath), Json) ?? new Config();

        var config = new Config();
        File.WriteAllText(FilePath, JsonSerializer.Serialize(config, Json));
        return config;
    }
}
