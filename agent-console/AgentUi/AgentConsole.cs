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
    private readonly StringBuilder _word = new();  // streamed text waiting for a word to end
    private int _spaces;
    private int _column;                           // 0 = at the start of a line

    public Theme Theme { get; private set; }
    public string ThemePath => _themePath;

    private AgentConsole(IAnsiConsole console, bool interactive, string themePath, Theme theme)
    {
        _console = console;
        _interactive = interactive;
        _themePath = themePath;
        Theme = theme;
    }

    /// <summary>Call once at start. Piped output and NO_COLOR give plain text.</summary>
    public static AgentConsole Create(IAnsiConsole? console = null, string? themePath = null)
    {
        var interactive = console?.Profile.Capabilities.Interactive ?? false;
        if (console is null)
        {
            Console.OutputEncoding = Encoding.UTF8;
            var plain = Console.IsOutputRedirected
                        || Environment.GetEnvironmentVariable("NO_COLOR") is { Length: > 0 };
            console = AnsiConsole.Create(plain
                ? new AnsiConsoleSettings { Ansi = AnsiSupport.No, ColorSystem = ColorSystemSupport.NoColors }
                : new AnsiConsoleSettings());
            interactive = !Console.IsInputRedirected && !Console.IsOutputRedirected;
        }

        themePath ??= Theme.DefaultPath;
        var problems = new List<string>();
        var ui = new AgentConsole(console, interactive, themePath, Theme.Load(themePath, problems));
        problems.ForEach(ui.Warn);
        return ui;
    }

    // ------------------------------------------------------------- theme

    /// <summary>Re-reads the theme file, so edits show without restarting.</summary>
    public void Reload()
    {
        var problems = new List<string>();
        Theme = Theme.Load(_themePath, problems);
        problems.ForEach(Warn);
    }

    public bool UsePreset(string name)
    {
        if (!Theme.PresetNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            return false;
        Theme.SavePreset(_themePath, name.ToLowerInvariant());
        Reload();
        return true;
    }

    // ------------------------------------------------------------- output

    public void Header(string title, params string[] lines)
    {
        EndLine();
        _console.Write(new Panel(new Text(Clean(string.Join('\n', lines)), new Style(Theme.Muted)))
        {
            Header = new PanelHeader($" [bold]{Markup.Escape(Clean(title))}[/] "),
            Border = Theme.Ascii ? BoxBorder.Ascii : BoxBorder.Rounded,
            BorderStyle = new Style(Theme.Accent),
            Width = Math.Min(_console.Profile.Width, 64),
        });
    }

    public void Section(string title)
    {
        EndLine();
        _console.WriteLine();
        _console.Write(new Rule($"[bold]{Markup.Escape(Clean(title))}[/]")
        {
            Justification = Justify.Left,
            Border = Theme.Ascii ? BoxBorder.Ascii : BoxBorder.Rounded,
            Style = new Style(Theme.Accent),
        });
    }

    public void Bullet(string text) => Marked(Theme.Ascii ? "-" : "•", Theme.Accent, text, Theme.Text);
    public void Success(string text) => Marked(Theme.Ascii ? "+" : "✓", Theme.Success, text, Theme.Success);
    public void Warn(string text) => Marked(Theme.Ascii ? "!" : "▲", Theme.Warning, text, Theme.Warning);
    public void Error(string text) => Marked(Theme.Ascii ? "x" : "✗", Theme.Error, text, Theme.Error);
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
        var parts = new[] { arguments, result is null ? null : (Theme.Ascii ? "-> " : "→ ") + result };
        var detail = Clean(string.Join("  ", parts.Where(p => !string.IsNullOrEmpty(p)))).ReplaceLineEndings(" | ");
        var room = Math.Max(0, Math.Min(_console.Profile.Width, MaxTextWidth) - name.Length - 7);
        if (detail.Length > room)
            detail = detail[..Math.Max(0, room - 3)] + "...";

        // Written in one go, ending in a new line: the spinner may be running, and it
        // wipes out a line that arrives in pieces.
        var line = new Paragraph();
        line.Append($"  {(Theme.Ascii ? "*" : "●")} {name}", new Style(Theme.Accent));
        line.Append("  " + detail + "\n", new Style(Theme.Muted));
        _console.Write(line);
    }

    /// <summary>An answer you already have in full. Use StreamAsync for one that is arriving.</summary>
    public void Answer(string text)
    {
        EndLine();
        _console.WriteLine();
        Flow(text.Trim());
        EndLine();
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
            table.AddColumn(new TableColumn(new Text(Clean(column), new Style(Theme.Accent))));
        foreach (var row in rows)
            table.AddRow(row.Select(cell => (IRenderable)new Text(Clean(cell), new Style(Theme.Text))).ToArray());
        _console.Write(table);
    }

    public void Timing(TimeSpan time)
    {
        if (Theme.ShowTiming)
            Info(time.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + " s");
    }

    /// <summary>
    /// Shows a reply as it arrives, with a spinner until the first text.
    /// Returns the whole reply, or "" if nothing came.
    /// </summary>
    public async Task<string> StreamAsync(IAsyncEnumerable<string> chunks, CancellationToken cancel = default)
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

        var animate = Theme.Spinner && _interactive && _console.Profile.Capabilities.Ansi;
        var found = animate
            ? await _console.Status()
                .Spinner(Theme.Ascii ? Spinner.Known.Line : Spinner.Known.Dots)
                .SpinnerStyle(new Style(Theme.Accent))
                .StartAsync("thinking", _ => FirstText())
            : await FirstText();
        if (!found)
            return "";

        var reply = new StringBuilder();
        _console.WriteLine();
        try
        {
            var text = reader.Current.TrimStart();
            while (true)
            {
                reply.Append(text);
                Flow(text);
                if (!await reader.MoveNextAsync())
                    break;
                text = reader.Current;
            }
        }
        finally
        {
            EndLine();
        }
        return reply.ToString().Trim();
    }

    // ------------------------------------------------------------- input

    /// <summary>The main prompt. Returns null when there is no more input.</summary>
    public string? ReadPrompt()
    {
        EndLine();
        _console.WriteLine();
        _console.Write(new Text(Theme.Ascii ? "> " : "❯ ", new Style(Theme.Prompt)));
        return Console.ReadLine();
    }

    public string Ask(string question)
    {
        EndLine();
        _console.Write(new Text(Clean(question) + " ", new Style(Theme.Accent)));
        return Console.ReadLine()?.Trim() ?? "";
    }

    /// <summary>Arrow-key menu; where that is not possible, you type the choice. Null if none.</summary>
    public string? Choose(string title, IReadOnlyList<string> choices)
    {
        EndLine();
        if (_interactive && _console.Profile.Capabilities.Ansi)
            return _console.Prompt(new SelectionPrompt<string>()
                .Title(Markup.Escape(Clean(title)))
                .HighlightStyle(new Style(Theme.Accent))
                .UseConverter(choice => Markup.Escape(Clean(choice)))
                .AddChoices(choices));

        var answer = Ask($"{title} ({string.Join(", ", choices)}):");
        return choices.FirstOrDefault(c => c.Equals(answer, StringComparison.OrdinalIgnoreCase));
    }

    // ------------------------------------------------------------- sample

    /// <summary>Every element on one screen, for trying colours.</summary>
    public void Sample()
    {
        Header("Sample screen", $"preset: {Theme.Preset}", "Every element an agent can show");
        Section("Yesterday");
        Bullet("Reviewed the integration design.");
        Bullet("A commit called \"[WIP] fix\" shows as written.");
        Tool("read_file", "name=shopping.txt", "milk, eggs, bread");
        Answer("This is how an answer looks. Long text wraps between words and stays indented, " +
               "so it is easy to tell apart from the tool lines and messages around it.");
        Table(["Model", "Writing speed"], [["qwen3.5:0.8b", "18 tokens/s"], ["qwen3.5:2b", "11 tokens/s"]]);
        Success("Saved the draft.");
        Warn("These numbers are not in the source: 73%");
        Error("Cannot reach Ollama.");
        Timing(TimeSpan.FromSeconds(3.4));
    }

    // ------------------------------------------------------------- helpers

    private void Marked(string symbol, Color symbolColor, string text, Color textColor)
    {
        EndLine();
        var grid = new Grid()
            .AddColumn(new GridColumn().NoWrap().PadLeft(2).PadRight(1))
            .AddColumn(new GridColumn().PadRight(0));
        grid.AddRow(new Text(symbol, new Style(symbolColor)), new Text(Clean(text), new Style(textColor)));
        _console.Write(grid);
    }

    // Writes whole words only, so a line never breaks in the middle of one.
    private void Flow(string text)
    {
        foreach (var c in Clean(text))
        {
            if (c == ' ')
            {
                FlushWord();
                _spaces++;
            }
            else if (c == '\n')
            {
                FlushWord();
                _console.WriteLine();
                _column = 0;
                _spaces = 0;
            }
            else
            {
                _word.Append(c);
            }
        }
    }

    private void FlushWord()
    {
        if (_word.Length == 0)
            return;
        var width = Math.Min(_console.Profile.Width, MaxTextWidth) - 1;
        if (_column > 0 && _column + _spaces + _word.Length > width)
        {
            _console.WriteLine();
            _column = 0;
            _spaces = 0;
        }

        var piece = (_column == 0 ? "  " : "") + new string(' ', _spaces) + _word;
        _console.Write(new Text(piece, new Style(Theme.Text)));
        _column += piece.Length;
        _spaces = 0;
        _word.Clear();
    }

    private void EndLine()
    {
        FlushWord();
        if (_column > 0)
            _console.WriteLine();
        _column = 0;
        _spaces = 0;
    }

    private static string Clean(string text) =>
        string.Concat(text.ReplaceLineEndings("\n").Replace("\t", "    ").Where(c => c == '\n' || !char.IsControl(c)));
}
