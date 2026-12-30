using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Spectre.Console;

namespace AgentUi;

/// <summary>
/// Puts themes together from two places: the built-in ones in themes.json, and your
/// theme.json, which picks one, adds your own and changes any of them.
/// A mistake in your file is reported and skipped; it never stops an agent.
/// </summary>
public static class ThemeStore
{
    private const string Fallback = "midnight";

    private static readonly string[] ColorNames =
        ["accent", "prompt", "text", "reply", "muted", "success", "warning", "error", "code", "onAccent"];

    private static readonly string[] OtherNames = ["base", "about", "background", "terminalBackground", "gradient"];

    private const string Template = """
        {
          // The theme to use. In the chat, /themes shows them all and /theme picks one.
          "preset": "midnight",

          // Your own themes, or changes to built-in ones. Remove the // to try one.
          "themes": {
            // "mine": { "base": "nord", "about": "My colours", "accent": "#88C0D0", "gradient": ["#8FBCBB", "#B48EAD"] },
            // "gruvbox": { "text": "#FBF1C7" }
          },
          // Names: accent, prompt, text, reply, muted, success, warning, error, code, onAccent, gradient

          // Changes applied on top of whichever theme is in use, for example "accent": "#00D7AF"
          "colors": {},
          "gradient": [],

          // "unicode" or "ascii" (use ascii if you see empty boxes)
          "symbols": "unicode",

          "banner": true,      // big block-letter title
          "answerBar": true,   // coloured bar beside replies
          "markdown": true,    // show bold, code and lists in replies
          "spinner": true,
          "showToolCalls": true,
          "showTiming": true
        }

        """;

    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private sealed class Settings
    {
        public string Preset { get; set; } = Fallback;
        public Dictionary<string, JsonElement>? Themes { get; set; }
        public Dictionary<string, string>? Colors { get; set; }
        public List<string>? Gradient { get; set; }
        public string Symbols { get; set; } = "unicode";
        public bool Spinner { get; set; } = true;
        public bool ShowToolCalls { get; set; } = true;
        public bool ShowTiming { get; set; } = true;
        public bool Banner { get; set; } = true;
        public bool AnswerBar { get; set; } = true;
        public bool Markdown { get; set; } = true;
    }

    public static string DefaultPath =>
        Environment.GetEnvironmentVariable("AGENT_UI_THEME") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".agent-ui", "theme.json");

    /// <summary>
    /// Reads your file, creating it the first time.
    /// <paramref name="preset"/> picks a theme for this run without saving it.
    /// </summary>
    public static ThemeSet Load(string path, ICollection<string> problems, string? preset = null)
    {
        var settings = Read(path, problems);
        var builtIn = BuiltIn();
        var own = OwnThemes(settings, problems);

        var names = builtIn.Keys.Concat(own.Keys.Where(n => !builtIn.ContainsKey(n))).ToList();
        var all = names
            .Select(name => Build(name, Merge(name, builtIn, own, [name], problems), settings, problems))
            .ToList();

        var wanted = preset ?? settings.Preset ?? "";
        var current = all.FirstOrDefault(t => t.Preset.Equals(wanted, StringComparison.OrdinalIgnoreCase));
        if (current is null)
        {
            problems.Add($"Unknown theme \"{wanted}\", using {Fallback}.");
            current = all.First(t => t.Preset == Fallback);
        }
        return new ThemeSet(Override(current, settings, problems), all);
    }

    /// <summary>Changes only the preset, so your comments and themes in the file stay.</summary>
    public static void SavePreset(string path, string preset)
    {
        var text = File.ReadAllText(path);
        var current = new Regex("^(\\s*\"preset\"\\s*:\\s*\")[^\"]*\"", RegexOptions.Multiline);
        if (!current.IsMatch(text))
            current = new Regex("(\"preset\"\\s*:\\s*\")[^\"]*\"");
        text = current.IsMatch(text)
            ? current.Replace(text, $"${{1}}{preset}\"", 1)
            : new Regex(@"\{").Replace(text, $"{{\n  \"preset\": {JsonSerializer.Serialize(preset)},", 1);
        File.WriteAllText(path, text);
    }

    private static Settings Read(string path, ICollection<string> problems)
    {
        try
        {
            if (!File.Exists(path))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(path, Template);
            }
            return JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), Json) ?? new Settings();
        }
        catch (Exception error) when (error is IOException or JsonException or UnauthorizedAccessException)
        {
            problems.Add($"Using the default theme. Could not read {path}: {error.Message}");
            return new Settings();
        }
    }

    private static Dictionary<string, Dictionary<string, JsonElement>> BuiltIn()
    {
        using var stream = typeof(ThemeStore).Assembly.GetManifestResourceStream("AgentUi.themes.json")
            ?? throw new InvalidOperationException("themes.json is missing from the library");
        using var document = JsonDocument.Parse(stream, Lenient);
        return document.RootElement.EnumerateObject().ToDictionary(
            theme => theme.Name, theme => Fields(theme.Value), StringComparer.OrdinalIgnoreCase);
    }

    private static Dictionary<string, Dictionary<string, JsonElement>> OwnThemes(
        Settings settings, ICollection<string> problems)
    {
        var own = new Dictionary<string, Dictionary<string, JsonElement>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in settings.Themes ?? [])
        {
            if (value.ValueKind != JsonValueKind.Object || name.Any(char.IsWhiteSpace))
            {
                problems.Add($"Theme \"{name}\" is skipped: it needs a name without spaces and a list of settings.");
                continue;
            }
            own[name] = Fields(value);
            foreach (var key in own[name].Keys)
                if (!ColorNames.Concat(OtherNames).Contains(key, StringComparer.OrdinalIgnoreCase))
                    problems.Add($"Unknown setting \"{key}\" in theme \"{name}\".");
        }
        return own;
    }

    private static Dictionary<string, JsonElement> Fields(JsonElement theme)
    {
        var fields = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in theme.EnumerateObject())
            fields[field.Name] = field.Value.Clone();
        return fields;
    }

    // A theme of yours starts from its "base" (or the built-in of the same name) and changes it.
    private static Dictionary<string, JsonElement> Merge(
        string name,
        Dictionary<string, Dictionary<string, JsonElement>> builtIn,
        Dictionary<string, Dictionary<string, JsonElement>> own,
        HashSet<string> seen,
        ICollection<string> problems)
    {
        builtIn.TryGetValue(name, out var shipped);
        if (!own.TryGetValue(name, out var mine))
            return new(shipped ?? builtIn[Fallback], StringComparer.OrdinalIgnoreCase);

        var from = mine.TryGetValue("base", out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()!
            : shipped is not null ? name : Fallback;

        Dictionary<string, JsonElement> merged;
        if (from.Equals(name, StringComparison.OrdinalIgnoreCase) && shipped is not null)
        {
            merged = new(shipped, StringComparer.OrdinalIgnoreCase);
        }
        else if ((!builtIn.ContainsKey(from) && !own.ContainsKey(from)) || !seen.Add(from))
        {
            problems.Add($"Theme \"{name}\" cannot start from \"{from}\", using {Fallback}.");
            merged = new(builtIn[Fallback], StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            merged = Merge(from, builtIn, own, seen, problems);
        }

        if (shipped is null && !mine.ContainsKey("about"))
            merged["about"] = JsonSerializer.SerializeToElement($"Your theme, based on {from}");
        foreach (var (key, setting) in mine)
            merged[key] = setting;
        return merged;
    }

    private static Theme Build(
        string name, Dictionary<string, JsonElement> fields, Settings settings, ICollection<string> problems)
    {
        string? Words(string key) =>
            fields.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        Color Ink(string key)
        {
            if (!fields.ContainsKey(key))
                return Color.Default;
            if (ParseHex(Words(key)) is { } color)
                return color;
            problems.Add($"\"{fields[key]}\" in theme \"{name}\" is not a colour like #7AA2F7.");
            return Color.Default;
        }

        var gradient = fields.TryGetValue("gradient", out var list) && list.ValueKind == JsonValueKind.Array
            ? Colors(list.EnumerateArray().Select(c => c.ValueKind == JsonValueKind.String ? c.GetString() : c.ToString()),
                problems)
            : [];

        return new Theme
        {
            Preset = name,
            About = Words("about") ?? "",
            Background = Words("background") ?? "dark",
            TerminalBackground = Ink("terminalBackground"),
            Accent = Ink("accent"),
            Prompt = Ink("prompt"),
            Text = Ink("text"),
            Reply = fields.ContainsKey("reply") ? Ink("reply") : null,
            Muted = Ink("muted"),
            Success = Ink("success"),
            Warning = Ink("warning"),
            Error = Ink("error"),
            Code = Ink("code"),
            OnAccent = Ink("onAccent"),
            Gradient = gradient,
            Ascii = "ascii".Equals(settings.Symbols, StringComparison.OrdinalIgnoreCase),
            Spinner = settings.Spinner,
            ShowToolCalls = settings.ShowToolCalls,
            ShowTiming = settings.ShowTiming,
            Banner = settings.Banner,
            AnswerBar = settings.AnswerBar,
            Markdown = settings.Markdown,
        };
    }

    // The top-level "colors" and "gradient" apply to whichever theme is in use.
    private static Theme Override(Theme theme, Settings settings, ICollection<string> problems)
    {
        var colors = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, hex) in settings.Colors ?? [])
        {
            if (!ColorNames.Contains(name, StringComparer.OrdinalIgnoreCase))
                problems.Add($"Unknown colour name \"{name}\" in the theme file.");
            else if (ParseHex(hex) is not { } color)
                problems.Add($"\"{hex}\" is not a colour like #7AA2F7.");
            else
                colors[name] = color;
        }
        var gradient = Colors(settings.Gradient ?? [], problems);

        if (theme.Preset == "plain")
            return theme;

        Color Pick(string name, Color current) => colors.TryGetValue(name, out var color) ? color : current;
        return theme with
        {
            Accent = Pick("accent", theme.Accent),
            Prompt = Pick("prompt", theme.Prompt),
            Text = Pick("text", theme.Text),
            Reply = colors.TryGetValue("reply", out var reply) ? reply : theme.Reply,
            Muted = Pick("muted", theme.Muted),
            Success = Pick("success", theme.Success),
            Warning = Pick("warning", theme.Warning),
            Error = Pick("error", theme.Error),
            Code = Pick("code", theme.Code),
            OnAccent = Pick("onAccent", theme.OnAccent),
            Gradient = gradient.Count > 0 ? gradient : theme.Gradient,
        };
    }

    private static List<Color> Colors(IEnumerable<string?> values, ICollection<string> problems)
    {
        var colors = new List<Color>();
        foreach (var hex in values)
        {
            if (ParseHex(hex) is { } color)
                colors.Add(color);
            else
                problems.Add($"\"{hex}\" is not a colour like #7AA2F7.");
        }
        return colors;
    }

    private static Color? ParseHex(string? hex) =>
        hex is ['#', ..] && hex.Length == 7
        && int.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)
            ? new Color((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb)
            : null;
}
