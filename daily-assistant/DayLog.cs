using System.Globalization;

namespace DailyAssistant;

public sealed record Entry(DateTime At, string Kind, string Text)
{
    public DateOnly Day => DateOnly.FromDateTime(At);
}

/// <summary>Your notes, one per line in a plain text file you can edit by hand.</summary>
public static class DayLog
{
    // next = the next working day (standup); plan = next week (weekly update).
    public static readonly string[] Kinds = ["done", "next", "plan", "decision", "win", "risk", "blocker", "ask"];

    private const string Format = "yyyy-MM-dd HH:mm";

    public static string FilePath => Path.Combine(Config.Folder, "log.txt");

    /// <summary>Adds a note such as "risk: test data is late". Without a kind it counts as done.</summary>
    public static Entry Add(string note, DateOnly? day)
    {
        var kind = "done";
        var colon = note.IndexOf(':');
        if (colon > 0 && Kinds.Contains(note[..colon].Trim().ToLowerInvariant()))
        {
            kind = note[..colon].Trim().ToLowerInvariant();
            note = note[(colon + 1)..];
        }

        note = note.ReplaceLineEndings(" ").Trim();
        if (note.Length == 0)
            throw new ArgumentException("the note is empty");

        var now = DateTime.Now;
        var at = day is { } d ? d.ToDateTime(TimeOnly.FromDateTime(now)) : now;
        File.AppendAllText(FilePath,
            $"{at.ToString(Format, CultureInfo.InvariantCulture)} | {kind} | {note}{Environment.NewLine}");
        return new Entry(at, kind, note);
    }

    public static IReadOnlyList<Entry> Read()
    {
        if (!File.Exists(FilePath))
            return [];

        var entries = new List<Entry>();
        foreach (var line in File.ReadLines(FilePath))
        {
            var parts = line.Split('|', 3, StringSplitOptions.TrimEntries);
            if (parts.Length == 3 && DateTime.TryParseExact(parts[0], Format, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var at))
                entries.Add(new Entry(at, parts[1].ToLowerInvariant(), parts[2]));
            else if (line.Trim().Length > 0)
                Console.Error.WriteLine($"Skipped a line I could not read in log.txt: {line}");
        }
        return entries;
    }
}
