using System.Globalization;
using System.Text;

namespace DailyAssistant;

/// <summary>
/// The weekly engagement update for leadership. Every line comes from your notes,
/// ordered so that what leadership needs is at the top.
/// </summary>
public static class LeadershipUpdate
{
    private static readonly (string Title, string[] Kinds)[] Sections =
    [
        ("Decisions and benefits", ["decision", "win"]),
        ("Risks and issues", ["risk", "blocker"]),
        ("Support needed", ["ask"]),
        ("Progress this week", ["done"]),
        ("Plan for next week", ["plan"]),
    ];

    private const string SummaryInstructions =
        "Summarise this weekly update for senior leadership in at most three sentences. " +
        "Use only facts in the update. Add no claims, causes or benefits. No heading and no bullets.";

    private const string EditInstructions =
        "Rewrite the summary as the change asks. Use only facts in the summary and add nothing. " +
        "Reply with the new summary only.";

    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));  // Monday

    /// <summary>The sections that have notes, and the names of those that do not.</summary>
    public static (string Body, List<string> Missing) Build(IReadOnlyList<Entry> log, DateOnly monday)
    {
        var week = log.Where(e => e.Day >= monday && e.Day < monday.AddDays(7)).OrderBy(e => e.At).ToList();
        var body = new StringBuilder();
        var missing = new List<string>();
        foreach (var (title, kinds) in Sections)
        {
            var notes = week.Where(e => kinds.Contains(e.Kind)).Select(e => e.Text).Distinct().ToList();
            if (notes.Count == 0)
            {
                missing.Add($"{title} ({kinds[0]}:)");
                continue;
            }

            body.Append($"\n## {title}\n");
            foreach (var note in notes)
                body.Append($"- {Writer.Sentence(note)}\n");
        }
        return (body.ToString(), missing);
    }

    public static async Task RunAsync(Config config, Writer? writer, DateOnly today, string? status)
    {
        var monday = WeekStart(today);
        var (body, missing) = Build(DayLog.Read(), monday);
        if (body.Length == 0)
        {
            Console.WriteLine($"No notes for the week of {monday:d MMMM yyyy}. Add some with: daily log \"done: ...\"");
            return;
        }

        var heading = new StringBuilder("# Weekly engagement update");
        if (config.Engagement.Length > 0)
            heading.Append($": {config.Engagement}");
        heading.Append($"\nWeek of {monday.ToString("d MMMM yyyy", CultureInfo.InvariantCulture)}");
        if (status is not null)  // your judgement, never the model's
            heading.Append($"\n\n**Overall status: {char.ToUpperInvariant(status[0])}{status[1..].ToLowerInvariant()}**");

        Console.WriteLine($"{heading}\n{body}");
        if (missing.Count > 0)
            Console.WriteLine($"Nothing logged for: {string.Join(", ", missing)}");

        var summary = writer is null ? null : await OfferSummaryAsync(writer, body);
        var top = summary is null ? heading.ToString() : $"{heading}\n\n## Summary\n{summary}";
        Console.WriteLine($"\nSaved: {Drafts.Save($"leadership-{monday:yyyy-MM-dd}", $"{top}\n{body}")}");
    }

    // Nothing the model writes goes into the update unless you type y.
    private static async Task<string?> OfferSummaryAsync(Writer writer, string body)
    {
        Console.WriteLine("\nModel's draft summary (check every claim, especially causes and numbers):\n");
        var summary = await writer.AskAsync(SummaryInstructions, body, 200);
        var source = body;
        while (true)
        {
            Writer.WarnAboutNewNumbers(source, summary);
            Console.Write("\nAdd it to the update? y = yes, Enter = no, or say what to change: ");
            var answer = Console.ReadLine()?.Trim() ?? "";
            if (answer.Equals("y", StringComparison.OrdinalIgnoreCase))
                return summary;
            if (answer.Length == 0 || answer.Equals("n", StringComparison.OrdinalIgnoreCase))
                return null;

            Console.WriteLine();
            source = body + " " + answer;
            summary = await writer.AskAsync(EditInstructions, $"Change: {answer}\n\nSummary:\n{summary}", 200);
        }
    }
}
