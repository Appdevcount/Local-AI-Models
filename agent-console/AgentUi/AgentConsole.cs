using System.Diagnostics;
using System.Globalization;
using System.Text;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace AgentUi;

/// <summary>
/// The one class an agent uses to show things and to ask for input.
/// Text passed in is shown as written: it is never read as Spectre markup, and
/// control characters are removed, so file or model text cannot restyle the screen.
/// </summary>
public sealed class AgentConsole
{
    private const int MaxTextWidth = 100;  // longer lines are hard to read

    private readonly IAnsiConsole _console;
    private readonly string _themePath;
    private readonly bool _interactive;
    private ThemeSet _themes;
    private string? _chosenForThisRun;     // a theme given in code or on the command line
    private ReplyWriter? _reply;           // set while a reply is streaming
    private bool _toolShown;               // a tool line was printed for the current reply

    public Theme Theme => _themes.Current;
    public IReadOnlyList<Theme> Themes => _themes.All;
    public string ThemePath => _themePath;

    private int Width => Math.Min(_console.Profile.Width, MaxTextWidth) - 1;

    private AgentConsole(IAnsiConsole console, bool interactive, string themePath, ThemeSet themes, string? preset)
    {
        _console = console;
        _interactive = interactive;
        _themePath = themePath;
        _themes = themes;
        _chosenForThisRun = preset;
    }

    /// <summary>
    /// Call once at start. Piped output and NO_COLOR give plain text.
    /// <paramref name="preset"/> picks a theme for this agent without changing the saved choice.
    /// </summary>
    public static AgentConsole Create(IAnsiConsole? console = null, string? themePath = null, string? preset = null)
    {
        var interactive = console?.Profile.Capabilities.Interactive ?? false;
        if (console is null)
        {
            ConsoleStyle.Remove();  // this class does its own styling
            Console.OutputEncoding = Encoding.UTF8;
            var plain = Console.IsOutputRedirected
                        || Environment.GetEnvironmentVariable("NO_COLOR") is { Length: > 0 };
            console = AnsiConsole.Create(plain
                ? new AnsiConsoleSettings { Ansi = AnsiSupport.No, ColorSystem = ColorSystemSupport.NoColors }
                : new AnsiConsoleSettings());
            interactive = !Console.IsInputRedirected && !Console.IsOutputRedirected;
        }

        themePath ??= ThemeStore.DefaultPath;
        var problems = new List<string>();
        var themes = ThemeStore.Load(themePath, problems, preset);
        var ui = new AgentConsole(console, interactive, themePath, themes, preset);
        problems.ForEach(ui.Warn);
        return ui;
    }

    // ------------------------------------------------------------- theme

    /// <summary>Re-reads the theme file, so edits show without restarting.</summary>
    public void Reload()
    {
        var problems = new List<string>();
        _themes = ThemeStore.Load(_themePath, problems, _chosenForThisRun);
        problems.ForEach(Warn);
    }

    /// <summary>Switches theme and saves the choice for every agent. False if there is no such theme.</summary>
    public bool UsePreset(string name)
    {
        var theme = Themes.FirstOrDefault(t => t.Preset.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (theme is null)
            return false;
        ThemeStore.SavePreset(_themePath, theme.Preset);
        _chosenForThisRun = null;
        Reload();
        return true;
    }

    /// <summary>Every theme with a small sample in its own colours, to compare them.</summary>
    public void ShowThemes()
    {
        EndLine();
        _console.WriteLine();
        var pad = Themes.Max(t => t.Preset.Length);
        foreach (var theme in Themes)
        {
            // Drawn on the theme's own background, so light themes can be judged on a dark terminal.
            var canvas = theme.TerminalBackground;
            Style On(Color color, Decoration decoration = Decoration.None) => new(color, canvas, decoration);

            var line = new Paragraph();
            line.Append(theme.Preset == Theme.Preset ? (Theme.Ascii ? "> " : "● ") : "  ", new Style(Theme.Accent));
            line.Append(" " + theme.Preset.PadRight(pad) + "  ", On(theme.Accent, Decoration.Bold));
            line.Append(" YOU ", BadgeFor(theme, theme.Prompt));
            line.Append(" ", On(theme.Text));
            line.Append(" tool ", BadgeFor(theme, theme.Accent));
            line.Append(" reply ", On(theme.ReplyColor));
            line.Append("code ", On(theme.Code));
            line.Append(Theme.Ascii ? "+ " : "✓ ", On(theme.Success));
            line.Append("! ", On(theme.Warning));
            line.Append(Theme.Ascii ? "x " : "✗ ", On(theme.Error));
            for (var i = 0; i < 10; i++)
                line.Append(Theme.Ascii ? "=" : "━", On(theme.Blend(i / 9.0)));
            line.Append(" ", On(theme.Text));
            line.Append("\n");
            _console.Write(line);

            var designed = canvas == Color.Default ? "" : $", designed on #{canvas.ToHex()}";
            _console.Write(new Padder(new Text(Clean($"{theme.About} ({theme.Background}{designed})"),
                new Style(Theme.Muted)), new Padding(pad + 5, 0, 0, 0)));
        }
    }

    // ------------------------------------------------------------- output

    /// <summary>The opening screen: a big title, then labelled facts such as the model.</summary>
    public void Header(string title, IReadOnlyList<(string Label, string Value)> facts, string? hint = null)
    {
        EndLine();
        _console.WriteLine();
        title = Clean(title);

        var big = Theme.Banner && !Theme.Ascii ? BlockFont.Render(title) : null;
        int size;
        if (big is var (top, bottom) && top.Length + 2 <= Width)
        {
            size = top.Length;
            Gradient("  " + top, size + 2);
            Gradient("  " + bottom, size + 2);
        }
        else
        {
            size = title.Length;
            Gradient("  " + title.ToUpperInvariant(), size + 2, Decoration.Bold);
        }
        var rule = Math.Max(1, Math.Min(Width - 2, Math.Max(size, 60)));
        Gradient("  " + new string(Theme.Ascii ? '=' : '━', rule), rule + 2);

        Color[] colors = [Theme.Accent, Theme.Prompt, Theme.Success, Theme.Warning];
        var pad = facts.Count == 0 ? 0 : facts.Max(f => f.Label.Length);
        for (var i = 0; i < facts.Count; i++)
        {
            var line = new Paragraph();
            line.Append("  ");
            line.Append($" {Clean(facts[i].Label).ToUpperInvariant().PadRight(pad)} ", Badge(colors[i % colors.Length]));
            line.Append("  " + Clean(facts[i].Value) + "\n", new Style(Theme.Text));
            _console.Write(line);
        }
        if (hint is not null)
            Info(hint);
    }

    public void Section(string title)
    {
        EndLine();
        _console.WriteLine();
        title = Clean(title);

        var line = new Paragraph();
        line.Append($"  {(Theme.Ascii ? "*" : "◆")} ", new Style(Theme.Accent));
        line.Append(title + " ", new Style(Theme.Text, decoration: Decoration.Bold));
        var count = Math.Max(3, Math.Min(Width, 62) - title.Length - 5);
        for (var i = 0; i < count; i++)
            line.Append(Theme.Ascii ? "-" : "─", new Style(Theme.Blend(i / (double)count)));
        line.Append("\n");
        _console.Write(line);
    }

    public void Bullet(string text)
    {
        EndLine();
        Columns(new Text(Theme.Ascii ? "-" : "▸", new Style(Theme.Prompt)), new Text(Clean(text), new Style(Theme.Text)));
    }

    public void Success(string text) => Notice(Theme.Ascii ? "+" : "✓", Theme.Success, text);
    public void Warn(string text) => Notice("!", Theme.Warning, text);
    public void Error(string text) => Notice(Theme.Ascii ? "x" : "✗", Theme.Error, text);

    public void Info(string text)
    {
        EndLine();
        _console.Write(new Padder(new Text(Clean(text), new Style(Theme.Muted)), new Padding(2, 0, 0, 0)));
    }

    /// <summary>One line saying which tool ran. Turn off with "showToolCalls": false.</summary>
    public void Tool(string name, string? arguments = null, string? result = null)
    {
        if (!Theme.ShowToolCalls)
            return;
        EndLine();

        name = Clean(name);
        var input = Clean(arguments ?? "").ReplaceLineEndings(" | ");
        var output = Clean(result ?? "").ReplaceLineEndings(" | ");
        if (output.Length > 0)
            output = (Theme.Ascii ? "-> " : "→ ") + output;
        var room = Math.Max(0, Width - name.Length - 11);
        input = Cut(input, output.Length == 0 ? room : room / 2);
        output = Cut(output, room - input.Length);

        // Written in one go, ending in a new line: the spinner may be running, and it
        // wipes out a line that arrives in pieces.
        var line = new Paragraph();
        line.Append("  ");
        line.Append($" {(Theme.Ascii ? "*" : "◆")} {name} ", Badge(Theme.Accent));
        if (input.Length > 0)
            line.Append("  " + input, new Style(Theme.Code));
        if (output.Length > 0)
            line.Append("  " + output, new Style(Theme.Muted));
        line.Append("\n");
        _console.Write(line);
        _toolShown = true;
    }

    /// <summary>An answer you already have in full. Use StreamAsync for one that is arriving.</summary>
    public void Answer(string text, string? speaker = null)
    {
        EndLine();
        _console.WriteLine();
        Speaker(speaker);
        var writer = new ReplyWriter(_console, Theme);
        writer.Write(Clean(text.Trim()));
        writer.Break();
    }

    public void Table(IReadOnlyList<string> columns, IEnumerable<IReadOnlyList<string>> rows)
    {
        EndLine();
        var table = new Table
        {
            Border = Theme.Ascii ? TableBorder.Ascii : TableBorder.Rounded,
            BorderStyle = new Style(Theme.Muted),
        };
        foreach (var column in columns)
            table.AddColumn(new TableColumn(new Text(Clean(column),
                new Style(Theme.Accent, decoration: Decoration.Bold))));
        foreach (var row in rows)
            table.AddRow(row.Select((cell, i) =>
                (IRenderable)new Text(Clean(cell), new Style(i == 0 ? Theme.Code : Theme.Text))).ToArray());
        _console.Write(new Padder(table, new Padding(2, 0, 0, 0)));
    }

    public void Timing(TimeSpan time, int? words = null)
    {
        if (!Theme.ShowTiming)
            return;
        var text = time.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s";
        if (words is { } count)
            text += $"  {(Theme.Ascii ? "|" : "·")}  {count} words";
        Info((Theme.Ascii ? "" : "↳ ") + text);
    }

    /// <summary>
    /// Shows a reply as it arrives, with a spinner until the first text.
    /// Returns the whole reply, or "" if nothing came.
    /// </summary>
    public async Task<string> StreamAsync(
        IAsyncEnumerable<string> chunks, CancellationToken cancel = default, string? speaker = null)
    {
        EndLine();
        await using var reader = chunks.GetAsyncEnumerator(cancel);

        async Task<bool> FirstText()
        {
            while (await reader.MoveNextAsync())
                if (!string.IsNullOrWhiteSpace(reader.Current))
                    return true;
            return false;
        }

        _console.WriteLine();  // space between the question and what follows
        _toolShown = false;
        var animate = Theme.Spinner && _interactive && _console.Profile.Capabilities.Ansi;
        if (!(animate ? await WithSpinner(FirstText) : await FirstText()))
            return "";

        var reply = new StringBuilder();
        if (_toolShown)
            _console.WriteLine();
        Speaker(speaker);
        _reply = new ReplyWriter(_console, Theme);
        try
        {
            var text = reader.Current.TrimStart();
            while (true)
            {
                reply.Append(text);
                _reply.Write(Clean(text));
                if (!await reader.MoveNextAsync())
                    break;
                text = reader.Current;
            }
        }
        finally
        {
            _reply.Break();
            _reply = null;
        }
        return reply.ToString().Trim();
    }

    // ------------------------------------------------------------- input

    /// <summary>The main prompt. Returns null when there is no more input.</summary>
    public string? ReadPrompt()
    {
        EndLine();
        _console.WriteLine();
        var line = new Paragraph();
        line.Append("  ");
        line.Append(" YOU ", Badge(Theme.Prompt));
        line.Append(Theme.Ascii ? " > " : " ❯ ", new Style(Theme.Prompt, decoration: Decoration.Bold));
        _console.Write(line);
        return Console.ReadLine();
    }

    public string Ask(string question)
    {
        EndLine();
        _console.Write(new Text($"  {Clean(question)} ", new Style(Theme.Accent)));
        return Console.ReadLine()?.Trim() ?? "";
    }

    /// <summary>Arrow-key menu; where that is not possible, you type the choice. Null if none.</summary>
    public string? Choose(string title, IReadOnlyList<string> choices) =>
        Menu(title, choices, choice => Markup.Escape(Clean(choice)));

    /// <summary>The theme menu, with each theme's colours and description beside its name.</summary>
    public string? ChooseTheme()
    {
        var pad = Themes.Max(t => t.Preset.Length) + 2;
        return Menu("Pick a theme", Themes.Select(t => t.Preset).ToList(), name =>
        {
            var theme = Themes.First(t => t.Preset == name);
            Color[] swatch = theme.Preset == "plain" ? [] : [theme.Accent, theme.Prompt, theme.Success, theme.Warning];
            var blocks = string.Concat(swatch.Select(c => $"[#{c.ToHex()}]{(Theme.Ascii ? "##" : "██")}[/]"));
            return Markup.Escape(Clean(name).PadRight(pad)) + blocks + new string(' ', 10 - swatch.Length * 2)
                   + Markup.Escape(Clean(theme.About) + (theme.Background == "light" ? " (light)" : ""));
        });
    }

    private string? Menu(string title, IReadOnlyList<string> choices, Func<string, string> markup)
    {
        EndLine();
        if (_interactive && _console.Profile.Capabilities.Ansi)
            return _console.Prompt(new SelectionPrompt<string>()
                .Title(Markup.Escape(Clean(title)))
                .PageSize(18)
                .HighlightStyle(new Style(Theme.Accent, decoration: Decoration.Bold))
                .UseConverter(markup)
                .AddChoices(choices));

        var answer = Ask($"{title} ({string.Join(", ", choices)}):");
        return choices.FirstOrDefault(c => c.Equals(answer, StringComparison.OrdinalIgnoreCase));
    }

    // ------------------------------------------------------------- sample

    /// <summary>Every element on one screen, for trying colours.</summary>
    public void Sample()
    {
        Header("Sample Agent", [("model", "qwen3.5:0.8b-q8_0"), ("theme", Theme.Preset)],
            "Every element an agent can show");
        Section("Tool calls and replies");
        Tool("calculator", "4823 * 77", "371371");
        Tool("get_date_time", result: "2026-12-30 (Wednesday), 14:00");
        Answer("""
            Here is **what a reply** looks like. Long text wraps between words and stays beside the bar, and `inline code` stands out.

            - A list item
            - Another one

            ```csharp
            var total = 4823 * 77;
            ```
            """, "Sample Agent");
        Section("Lists, tables and messages");
        Bullet("Reviewed the integration design.");
        Bullet("A commit called \"[WIP] fix\" shows as written.");
        Table(["Model", "Writing speed"], [["qwen3.5:0.8b", "18 tokens/s"], ["qwen3.5:2b", "11 tokens/s"]]);
        Success("Saved the draft.");
        Warn("These numbers are not in the source: 73%");
        Error("Cannot reach Ollama.");
        Timing(TimeSpan.FromSeconds(3.4), 42);
    }

    // ------------------------------------------------------------- helpers

    private Style Badge(Color background) => BadgeFor(Theme, background);

    private static Style BadgeFor(Theme theme, Color background) => background == Color.Default
        ? new Style(decoration: Decoration.Bold)
        : new Style(theme.OnAccent, background, Decoration.Bold);

    // Colours a line from the first gradient colour to the last, across "span" columns.
    private void Gradient(string text, int span, Decoration decoration = Decoration.None)
    {
        var line = new Paragraph();
        var column = 0;
        foreach (var rune in text.EnumerateRunes())
            line.Append(rune.ToString(),
                new Style(Theme.Blend(column++ / (double)Math.Max(1, span - 1)), decoration: decoration));
        line.Append("\n");
        _console.Write(line);
    }

    private void Speaker(string? name)
    {
        if (name is not null)
            Gradient($"  {(Theme.Ascii ? "*" : "✦")} {Clean(name)}", name.Length + 4, Decoration.Bold);
    }

    private void Notice(string symbol, Color color, string text)
    {
        EndLine();
        Columns(new Text($" {symbol} ", Badge(color)), new Text(Clean(text), new Style(color)));
    }

    // A mark, then text that wraps under itself rather than under the mark.
    private void Columns(IRenderable mark, IRenderable text)
    {
        var grid = new Grid()
            .AddColumn(new GridColumn().NoWrap().PadLeft(2).PadRight(1))
            .AddColumn(new GridColumn().PadRight(0));
        grid.AddRow(mark, text);
        _console.Write(grid);
    }

    private async Task<bool> WithSpinner(Func<Task<bool>> work) =>
        await _console.Status()
            .Spinner(Theme.Ascii ? Spinner.Known.Line : Spinner.Known.Aesthetic)
            .SpinnerStyle(new Style(Theme.Accent))
            .StartAsync(Waiting(0), async status =>
            {
                var task = work();
                var watch = Stopwatch.StartNew();
                while (await Task.WhenAny(task, Task.Delay(250)) != task)
                    status.Status(Waiting((int)watch.Elapsed.TotalSeconds));
                return await task;
            });

    private string Waiting(int seconds)
    {
        var text = seconds == 0 ? "thinking" : $"thinking {seconds}s";
        return Theme.Muted == Color.Default ? text : $"[#{Theme.Muted.ToHex()}]{text}[/]";
    }

    private void EndLine() => _reply?.Break();

    private static string Cut(string text, int room) =>
        text.Length <= room ? text : room < 4 ? "" : text[..(room - 3)] + "...";

    private static string Clean(string text) =>
        string.Concat(text.ReplaceLineEndings("\n").Replace("\t", "    ").Where(c => c == '\n' || !char.IsControl(c)));
}
