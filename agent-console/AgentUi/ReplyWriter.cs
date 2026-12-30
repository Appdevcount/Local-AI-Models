using System.Text;
using Spectre.Console;

namespace AgentUi;

/// <summary>
/// Prints a reply as it arrives: whole words only, wrapped and indented. On a colour terminal it
/// also draws the side bar and shows a little Markdown (bold, code, headings, lists, code blocks).
/// A bold or code mark is removed only once its closing partner arrives, so text is not lost.
/// Piped output is left exactly as the model wrote it.
/// </summary>
internal sealed class ReplyWriter(IAnsiConsole console, Theme theme)
{
    private const int MaxWidth = 100;
    private const int MaxSpan = 80;  // a longer bold or code run is shown as typed

    private readonly bool _rich = console.Profile.Capabilities.Ansi;
    private readonly StringBuilder _word = new();   // letters waiting for their word to end
    private readonly List<(int Spaces, string Word)> _held = [];
    private string? _mark;       // "**" or "`" while waiting for the closing one
    private int _spaces;
    private int? _spacesAfterMark;
    private int _column;         // 0 = nothing on this line yet
    private int _start;          // where the text of this line begins
    private int _hang;           // extra indent for a list item that wraps
    private int _blankLines;     // held back, so a reply never ends in empty lines
    private int _lines;
    private bool _heading;
    private bool _inCode;
    private bool _skipLine;      // the rest of a ``` line

    private bool Marks => _rich && theme.Markdown;
    private bool Bar => _rich && theme.AnswerBar;
    private Style Normal => _heading
        ? new Style(theme.Accent, decoration: Decoration.Bold)
        : new Style(theme.ReplyColor);

    /// <summary>Takes the next piece of the reply, already free of control characters.</summary>
    public void Write(string text)
    {
        foreach (var c in text)
        {
            if (c == '\n')
            {
                if (_inCode && !_skipLine)
                {
                    CodeLine();
                    continue;
                }
                EndWord();
                if (_skipLine)
                    _skipLine = false;
                else
                    NewLine();
            }
            else if (_skipLine)
            {
                continue;
            }
            else if (c == ' ' && !_inCode)
            {
                EndWord();
                _spaces++;
            }
            else
            {
                _word.Append(c);
            }
        }
    }

    /// <summary>Writes what is waiting and ends the line, for example before a tool line.</summary>
    public void Break()
    {
        if (_inCode)
        {
            if (_word.Length > 0)
                CodeLine();
            return;
        }
        EndWord();
        ReleaseHeld();
        if (_column > 0)
            console.WriteLine();
        _column = 0;
        _spaces = 0;
    }

    private void EndWord()
    {
        if (_word.Length == 0)
            return;
        var word = _word.ToString();
        _word.Clear();

        if (_mark is not null)
        {
            Hold(word);
            return;
        }
        if (Marks && _column == 0 && LineMark(word))
            return;
        if (Marks && Opening(word) is var (mark, at))
        {
            var close = word.IndexOf(mark, Math.Min(word.Length, at + mark.Length + 1), StringComparison.Ordinal);
            if (close < 0)
            {
                _mark = mark;
                Hold(word);
                return;
            }
            Emit(TakeSpaces(), (word[..at], Normal), (word[(at + mark.Length)..close], Styled(mark)),
                (word[(close + mark.Length)..], Normal));
            return;
        }
        Emit(TakeSpaces(), (word, Normal));
    }

    // Headings, list marks and code fences count only as the first word of a line.
    private bool LineMark(string word)
    {
        if (word.StartsWith("```", StringComparison.Ordinal))
        {
            _inCode = true;
            _skipLine = true;
            _spaces = 0;
            return true;
        }
        if (word.Length <= 6 && word.All(c => c == '#'))
        {
            _heading = true;
            _spaces = 0;
            _spacesAfterMark = 0;
            return true;
        }

        var bullet = word is "-" or "*" or "•";
        var number = word.Length is > 1 and <= 4 && word[^1] is '.' or ')' && word[..^1].All(char.IsAsciiDigit);
        if (!bullet && !number)
            return false;

        var mark = bullet ? (theme.Ascii ? "-" : "▸") : word;
        var indent = TakeSpaces();
        Emit(indent, (mark, new Style(theme.Prompt, decoration: Decoration.Bold)));
        _hang = indent + mark.Length + 1;
        _spacesAfterMark = 1;
        return true;
    }

    private static (string Mark, int At)? Opening(string word)
    {
        var at = 0;
        while (at < word.Length && word[at] is '(' or '"' or '\'')
            at++;

        var rest = word.AsSpan(at);
        if (rest.Length > 2 && rest.StartsWith("**") && (char.IsLetterOrDigit(rest[2]) || rest[2] is '"' or '\'' or '`'))
            return ("**", at);
        if (rest.Length > 1 && rest[0] == '`' && rest[1] != '`')
            return ("`", at);
        return null;
    }

    private Style Styled(string mark) => mark == "`"
        ? new Style(theme.Code)
        : new Style(theme.Prompt, decoration: Decoration.Bold);

    // Keeps the words of an open span until it closes, gets too long or the line ends.
    private void Hold(string word)
    {
        _held.Add((TakeSpaces(), word));
        if (_held.Count > 1 && word.IndexOf(_mark!, StringComparison.Ordinal) > 0)
            EmitSpan();
        else if (_held.Sum(h => h.Spaces + h.Word.Length) > MaxSpan)
            ReleaseHeld();
    }

    private void EmitSpan()
    {
        var mark = _mark!;
        _mark = null;
        for (var i = 0; i < _held.Count; i++)
        {
            var (spaces, word) = _held[i];
            var before = "";
            var after = "";
            if (i == 0)
            {
                var at = word.IndexOf(mark, StringComparison.Ordinal);
                before = word[..at];
                word = word[(at + mark.Length)..];
            }
            if (i == _held.Count - 1)
            {
                var at = word.IndexOf(mark, StringComparison.Ordinal);
                after = word[(at + mark.Length)..];
                word = word[..at];
            }
            Emit(spaces, (before, Normal), (word, Styled(mark)), (after, Normal));
        }
        _held.Clear();
    }

    // No closing mark came: show the words exactly as typed.
    private void ReleaseHeld()
    {
        _mark = null;
        foreach (var (spaces, word) in _held)
            Emit(spaces, (word, Normal));
        _held.Clear();
    }

    private int TakeSpaces()
    {
        var spaces = _spacesAfterMark ?? _spaces;
        _spacesAfterMark = null;
        _spaces = 0;
        return spaces;
    }

    private void Emit(int spaces, params (string Text, Style Style)[] parts)
    {
        var length = parts.Sum(p => p.Text.Length);
        if (length == 0)
            return;

        var width = Math.Min(console.Profile.Width, MaxWidth) - 1;
        var line = new Paragraph();
        if (_column > _start && _column + spaces + length > width)
        {
            console.WriteLine();
            _column = 0;
            spaces = 0;
        }
        if (_column == 0)
        {
            BlankLines();
            Gutter(line);
            if (_hang > 0)
                line.Append(new string(' ', _hang));
            _column += _hang;
            _start = _column;
        }

        if (spaces > 0)
            line.Append(new string(' ', spaces));
        foreach (var (text, style) in parts)
            if (text.Length > 0)
                line.Append(text, style);
        console.Write(line);
        _column += spaces + length;
    }

    private void Gutter(Paragraph line)
    {
        if (!Bar)
        {
            line.Append("  ");
            _column = 2;
            return;
        }
        // The bar shades from one end of the gradient to the other and back, line by line.
        var step = _lines++ % 12;
        line.Append(theme.Ascii ? "  | " : "  ▎ ", new Style(theme.Blend((step <= 6 ? step : 12 - step) / 6.0)));
        _column = 4;
    }

    private void BlankLines()
    {
        for (; _blankLines > 0; _blankLines--)
        {
            if (Bar)
            {
                var line = new Paragraph();
                Gutter(line);
                console.Write(line);
                _column = 0;
            }
            console.WriteLine();
        }
    }

    private void NewLine()
    {
        ReleaseHeld();
        if (_column > 0)
            console.WriteLine();
        else
            _blankLines++;
        _column = 0;
        _spaces = 0;
        _spacesAfterMark = null;
        _hang = 0;
        _heading = false;
    }

    // Code is printed as it is, with no bar and no wrapping, so it copies cleanly.
    private void CodeLine()
    {
        var code = _word.ToString();
        _word.Clear();
        if (code.TrimStart().StartsWith("```", StringComparison.Ordinal))
        {
            _inCode = false;
            return;
        }

        BlankLines();
        var width = console.Profile.Width;
        console.Profile.Width = Math.Max(width, code.Length + 8);  // stops a long line being folded
        console.Write(new Text("      " + code, new Style(theme.Code)));
        console.WriteLine();
        console.Profile.Width = width;
    }
}
