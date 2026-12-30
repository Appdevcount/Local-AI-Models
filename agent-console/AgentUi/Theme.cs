using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Spectre.Console;

namespace AgentUi;

/// <summary>How every agent looks and behaves. Read from one JSON file shared by all of them.</summary>
public sealed record Theme
{
    public required string Preset { get; init; }
    public required Color Accent { get; init; }
    public required Color Prompt { get; init; }
    public required Color Text { get; init; }
    public required Color Muted { get; init; }
    public required Color Success { get; init; }
    public required Color Warning { get; init; }
    public required Color Error { get; init; }
    public bool Ascii { get; init; }
    public bool Spinner { get; init; } = true;
    public bool ShowToolCalls { get; init; } = true;
    public bool ShowTiming { get; init; } = true;

    public static IReadOnlyList<string> PresetNames { get; } = ["midnight", "ember", "light", "plain"];

    private static readonly string[] ColorNames = ["accent", "prompt", "muted", "success", "warning", "error", "text"];

    // Same order as ColorNames. "text" is left to the terminal, so it suits any background.
    private static readonly Dictionary<string, string[]> Palettes = new()
    {
        ["midnight"] = ["#7AA2F7", "#BB9AF7", "#737AA2", "#9ECE6A", "#E0AF68", "#F7768E"],
        ["ember"] = ["#FF9E64", "#FF6AC1", "#8C8279", "#A6D189", "#E5C07B", "#FF6B6B"],
        ["light"] = ["#2456C4", "#6A3FB5", "#5F6368", "#2E7D32", "#9A6700", "#C62828"],
        ["plain"] = [],
    };

    private const string Template = """
        {
          // midnight, ember, light or plain
          "preset": "midnight",

          // Change single colours of the preset, for example "accent": "#00D7AF"
          // Names: accent, prompt, text, muted, success, warning, error
          "colors": {},

          // "unicode" or "ascii" (use ascii if you see empty boxes)
          "symbols": "unicode",

          "spinner": true,
          "showToolCalls": true,
          "showTiming": true
        }

        """;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed class Settings
    {
        public string Preset { get; set; } = "midnight";
        public Dictionary<string, string>? Colors { get; set; }
        public string Symbols { get; set; } = "unicode";
        public bool Spinner { get; set; } = true;
        public bool ShowToolCalls { get; set; } = true;
        public bool ShowTiming { get; set; } = true;
    }

    public static string DefaultPath =>
        Environment.GetEnvironmentVariable("AGENT_UI_THEME") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agent-ui", "theme.json");

    /// <summary>Reads the file, creating it the first time. A bad file never stops an agent.</summary>
    public static Theme Load(string path, ICollection<string> problems)
    {
        var settings = new Settings();
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(path, Template);
            }
            settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Json) ?? new Settings();
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            problems.Add($"Using the default theme. Could not read {path}: {error.Message}");
        }

        var preset = settings.Preset?.ToLowerInvariant() ?? "";
        if (!Palettes.ContainsKey(preset))
        {
            problems.Add($"Unknown preset \"{settings.Preset}\", using midnight.");
            preset = "midnight";
        }

        var colors = ColorNames.ToDictionary(n => n, _ => Color.Default, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, hex) in ColorNames.Zip(Palettes[preset]))
            colors[name] = ParseHex(hex)!.Value;

        foreach (var (name, hex) in settings.Colors ?? [])
        {
            if (!colors.ContainsKey(name))
                problems.Add($"Unknown colour name \"{name}\" in the theme file.");
            else if (ParseHex(hex) is not { } color)
                problems.Add($"\"{hex}\" is not a colour like #7AA2F7.");
            else if (preset != "plain")
                colors[name] = color;
        }

        return new Theme
        {
            Preset = preset,
            Accent = colors["accent"],
            Prompt = colors["prompt"],
            Text = colors["text"],
            Muted = colors["muted"],
            Success = colors["success"],
            Warning = colors["warning"],
            Error = colors["error"],
            Ascii = "ascii".Equals(settings.Symbols, StringComparison.OrdinalIgnoreCase),
            Spinner = settings.Spinner,
            ShowToolCalls = settings.ShowToolCalls,
            ShowTiming = settings.ShowTiming,
        };
    }

    /// <summary>Changes only the preset, so your comments and colours in the file stay.</summary>
    public static void SavePreset(string path, string preset)
    {
        var text = File.ReadAllText(path);
        var current = new Regex("(\"preset\"\\s*:\\s*\")[^\"]*\"");
        text = current.IsMatch(text)
            ? current.Replace(text, $"${{1}}{preset}\"", 1)
            : new Regex(@"\{").Replace(text, $"{{\n  \"preset\": \"{preset}\",", 1);
        File.WriteAllText(path, text);
    }

    private static Color? ParseHex(string? hex) =>
        hex is ['#', ..] && hex.Length == 7
        && int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
            ? new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : null;
}
