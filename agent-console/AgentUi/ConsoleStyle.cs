using System.Text;
using System.Text.RegularExpressions;
using Spectre.Console;

namespace AgentUi;

/// <summary>
/// Gives a program's ordinary Console.WriteLine output the theme's colours, so an existing
/// agent needs no code changes. Only the screen changes: piped or redirected output, NO_COLOR
/// and the "plain" theme leave everything exactly as it was.
/// </summary>
public static class ConsoleStyle
{
    private static (TextWriter Out, TextWriter Error)? _original;

    public static void Apply()
    {
        if (_original is not null || Console.IsOutputRedirected
            || Environment.GetEnvironmentVariable("NO_COLOR") is { Length: > 0 })
            return;
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
            // Creating a Spectre console also switches colour support on in older Windows consoles.
            if (!AnsiConsole.Create(new AnsiConsoleSettings()).Profile.Capabilities.Ansi)
                return;
            var theme = ThemeStore.Load(ThemeStore.DefaultPath, new List<string>()).Current;
            if (theme.Preset == "plain")
                return;

            _original = (Console.Out, Console.Error);
            var output = Wrap(Console.Out, theme);
            Console.SetOut(output);
            if (!Console.IsErrorRedirected)
                Console.SetError(Wrap(Console.Error, theme, errors: true));
            AppDomain.CurrentDomain.ProcessExit += (_, _) => output.Flush();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A look is never worth stopping an agent for.
        }
    }

    /// <summary>Puts the console back as it was.</summary>
    public static void Remove()
    {
        if (_original is not var (output, error))
            return;
        Console.Out.Flush();
        Console.SetOut(output);
        Console.SetError(error);
        _original = null;
    }

    /// <summary>A writer that styles what passes through it on the way to <paramref name="target"/>.</summary>
    public static TextWriter Wrap(TextWriter target, Theme theme, bool errors = false) =>
        new StyledWriter(target, theme, errors);
}

// Styles one line at a time by how it begins, and still passes text on as it arrives.
internal sealed partial class StyledWriter(TextWriter target, Theme theme, bool errors) : TextWriter
{
    private const string Reset = "\u001b[0m";

    private static readonly string[] Marks =
        ["# ", "## ", "### ", "- ", "  -> ", "  !! ", "Saved: ", "Noted (", "Skipped ", "Nothing ", "Model's take: ", "**"];

    private readonly StringBuilder _held = new();  // the start of a line whose kind is not clear yet
    private Color? _ink;                           // set once the line is under way
    private int _rule;                             // length of the line to draw under a title

    public override Encoding Encoding => target.Encoding;

    public override void Write(char value) => Write(value.ToString());
    public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));
    public override void WriteLine() => Write("\n");
    public override void WriteLine(string? value) => Write(value + "\n");

    public override void Write(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return;
        if (value.Contains('\u001b'))  // already styled by someone else
        {
            Release();
            target.Write(value);
            return;
        }

        var start = 0;
        while (true)
        {
            var end = value.IndexOf('\n', start);
            Add(value[start..(end < 0 ? value.Length : end)].TrimEnd('\r'), end >= 0);
            if (end < 0)
                break;
            start = end + 1;
        }
    }

    public override void Flush()
    {
        Release();
        target.Flush();
    }

    private void Add(string piece, bool newLine)
    {
        if (_ink is null)
        {
            _held.Append(piece);
            if (!newLine && (_held.Length == 0 || MayBeAMark(_held.ToString())))
                return;
            Release();
        }
        else if (piece.Length > 0)
        {
            target.Write(Paint(piece, _ink.Value));
        }

        if (!newLine)
            return;
        target.Write(Environment.NewLine);
        if (_rule > 0)
            target.Write(Gradient(new string(theme.Ascii ? '=' : '━', _rule)) + Environment.NewLine);
        _rule = 0;
        _ink = null;
    }

    private static bool MayBeAMark(string text) =>
        Marks.Any(mark => mark.Length > text.Length && mark.StartsWith(text, StringComparison.Ordinal));

    private void Release()
    {
        if (_held.Length == 0)
            return;
        var text = _held.ToString();
        _held.Clear();
        _ink = Open(text);
    }

    // Writes the beginning of a line and returns the colour for whatever follows on it.
    private Color Open(string text)
    {
        if (errors)
        {
            var color = text.StartsWith("Skipped ", StringComparison.Ordinal) ? theme.Warning : theme.Error;
            target.Write(Paint(text, color));
            return color;
        }

        if (text.StartsWith("# ", StringComparison.Ordinal))
        {
            var title = text[2..];
            _rule = Math.Min(60, title.Length);
            target.Write(Gradient(title, bold: true));
        }
        else if (text.StartsWith("## ", StringComparison.Ordinal) || text.StartsWith("### ", StringComparison.Ordinal))
        {
            target.Write(Paint((theme.Ascii ? "* " : "◆ ") + text.TrimStart('#', ' '), theme.Accent, bold: true));
        }
        else if (text.StartsWith("- ", StringComparison.Ordinal))
        {
            target.Write(Paint(theme.Ascii ? "- " : "▸ ", theme.Prompt, bold: true) + Inline(text[2..]));
        }
        else if (ToolLine().Match(text) is { Success: true } tool)
        {
            target.Write("  " + Badge($"{(theme.Ascii ? "*" : "◆")} {tool.Groups["name"].Value}", theme.Accent)
                         + "  " + Paint(tool.Groups["input"].Value, theme.Code)
                         + "  " + Paint((theme.Ascii ? "-> " : "→ ") + tool.Groups["result"].Value, theme.Muted));
        }
        else if (text.StartsWith("Saved: ", StringComparison.Ordinal))
        {
            target.Write(Badge(theme.Ascii ? "+" : "✓", theme.Success) + Paint(" Saved ", theme.Success)
                         + Paint(text[7..], theme.Muted));
        }
        else if (text.StartsWith("Noted (", StringComparison.Ordinal))
        {
            target.Write(Badge(theme.Ascii ? "+" : "✓", theme.Success) + " " + Inline(text));
        }
        else if (text.StartsWith("  !! ", StringComparison.Ordinal))
        {
            target.Write(Badge("!", theme.Warning) + " " + Paint(text[5..], theme.Warning));
        }
        else if (text.StartsWith("Skipped ", StringComparison.Ordinal))
        {
            target.Write(Paint(text, theme.Warning));
            return theme.Warning;
        }
        else if (text.StartsWith("Nothing ", StringComparison.Ordinal))
        {
            target.Write(Paint(text, theme.Muted));
            return theme.Muted;
        }
        else if (text.StartsWith("Model's take: ", StringComparison.Ordinal))
        {
            target.Write(Paint("Model's take: ", theme.Prompt, bold: true) + Inline(text[14..]));
        }
        else
        {
            target.Write(Inline(text));
        }
        return theme.ReplyColor;
    }

    // Bold, code and web addresses inside a line.
    private string Inline(string text)
    {
        var result = new StringBuilder();
        var done = 0;
        foreach (Match match in Highlights().Matches(text))
        {
            result.Append(Paint(text[done..match.Index], theme.ReplyColor));
            result.Append(
                match.Groups["bold"] is { Success: true } bold ? Paint(bold.Value, theme.Prompt, bold: true)
                : match.Groups["code"] is { Success: true } code ? Paint(code.Value, theme.Code)
                : Paint(match.Value, theme.Accent));
            done = match.Index + match.Length;
        }
        return result.Append(Paint(text[done..], theme.ReplyColor)).ToString();
    }

    private static string Paint(string text, Color color, bool bold = false, Color? background = null)
    {
        var codes = (bold ? "\u001b[1m" : "")
                    + (color == Color.Default ? "" : $"\u001b[38;2;{color.R};{color.G};{color.B}m")
                    + (background is { } back && back != Color.Default ? $"\u001b[48;2;{back.R};{back.G};{back.B}m" : "");
        return codes.Length == 0 || text.Length == 0 ? text : codes + text + Reset;
    }

    private string Badge(string text, Color background) => Paint($" {text} ", theme.OnAccent, bold: true, background);

    private string Gradient(string text, bool bold = false)
    {
        var result = new StringBuilder();
        var column = 0;
        foreach (var rune in text.EnumerateRunes())
            result.Append(Paint(rune.ToString(), theme.Blend(column++ / (double)Math.Max(1, text.Length - 1)), bold));
        return result.ToString();
    }

    [GeneratedRegex(@"^\s*-> (?<name>\w+)\((?<input>.*?)\) = (?<result>.*)$")]
    private static partial Regex ToolLine();

    // A ** or ` pair is only styled when complete, so text such as 2**10 or **/bin/** stays as written.
    [GeneratedRegex(@"\*\*(?=[\w""'`])(?<bold>.+?)(?<=[^\s/*])\*\*|`(?<code>[^`]+)`|https?://\S+")]
    private static partial Regex Highlights();
}
