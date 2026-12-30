using Spectre.Console;

namespace AgentUi;

/// <summary>One look: colours from a theme, plus the switches from your theme.json.</summary>
public sealed record Theme
{
    public required string Preset { get; init; }
    public string About { get; init; } = "";
    public string Background { get; init; } = "dark";          // the kind of terminal it suits
    public Color TerminalBackground { get; init; }             // the exact colour it was designed on
    public required Color Accent { get; init; }
    public required Color Prompt { get; init; }
    public required Color Text { get; init; }
    public Color? Reply { get; init; }                         // what the agent says
    public Color ReplyColor => Reply ?? Text;                  // text colour unless a theme sets reply
    public required Color Muted { get; init; }
    public required Color Success { get; init; }
    public required Color Warning { get; init; }
    public required Color Error { get; init; }
    public required Color Code { get; init; }
    public required Color OnAccent { get; init; }              // text on a coloured badge
    public required IReadOnlyList<Color> Gradient { get; init; }
    public bool Ascii { get; init; }
    public bool Spinner { get; init; } = true;
    public bool ShowToolCalls { get; init; } = true;
    public bool ShowTiming { get; init; } = true;
    public bool Banner { get; init; } = true;
    public bool AnswerBar { get; init; } = true;
    public bool Markdown { get; init; } = true;

    /// <summary>A colour along the gradient, from 0 (start) to 1 (end).</summary>
    public Color Blend(double position)
    {
        if (Gradient.Count < 2)
            return Gradient.Count == 0 ? Color.Default : Gradient[0];

        var x = Math.Clamp(position, 0, 1) * (Gradient.Count - 1);
        var i = Math.Min((int)x, Gradient.Count - 2);
        byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * (x - i));
        var (a, b) = (Gradient[i], Gradient[i + 1]);
        return new Color(Mix(a.R, b.R), Mix(a.G, b.G), Mix(a.B, b.B));
    }
}

/// <summary>The theme in use, and every theme there is to choose from.</summary>
public sealed record ThemeSet(Theme Current, IReadOnlyList<Theme> All);
