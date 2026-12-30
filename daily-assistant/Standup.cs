using System.Globalization;
using System.Text;

namespace DailyAssistant;

public sealed record StandupFacts(
    DateOnly Since, List<string> Before, List<Commit> BeforeCommits,
    List<string> DoneToday, List<Commit> TodayCommits, List<string> Planned, List<string> Blockers);

/// <summary>
/// Your notes and commit messages exactly as written. With --ai, a long list of
/// commits is condensed by the model.
/// </summary>
public static class Standup
{
    private const int MaxCommitLines = 4;

    private const string Instructions =
        "Summarise these commit messages as at most three short standup bullets, each starting with '- '. " +
        "Use only what is written and add nothing. Output only the bullets.";

    /// <summary>Plain C# decides what belongs where.</summary>
    public static StandupFacts Gather(IReadOnlyList<Entry> log, IReadOnlyList<Commit> commits, DateOnly today)
    {
        var finished = log.Where(e => e.Kind is "done" or "win" or "decision").ToList();

        // The last day you recorded anything, so a Monday picks up Friday.
        var since = finished.Select(e => e.Day).Concat(commits.Select(c => c.Day))
            .Where(d => d < today && d >= today.AddDays(-14))
            .Select(d => (DateOnly?)d).Max() ?? PreviousWorkingDay(today);

        List<string> Texts(IEnumerable<Entry> entries) => entries.Select(e => e.Text).Distinct().ToList();

        return new StandupFacts(
            since,
            Texts(finished.Where(e => e.Day >= since && e.Day < today)),
            commits.Where(c => c.Day >= since && c.Day < today).ToList(),
            Texts(finished.Where(e => e.Day == today)),
            commits.Where(c => c.Day == today).ToList(),
            Texts(log.Where(e => e.Kind == "next" && e.Day >= since && e.Day <= today)),
            Texts(log.Where(e => e.Kind == "blocker" && e.Day > today.AddDays(-7) && e.Day <= today)));
    }

    public static async Task RunAsync(Config config, Writer? writer, DateOnly today)
    {
        var facts = Gather(DayLog.Read(), Git.MyCommits(config.Repos, today.AddDays(-14)), today);
        var culture = CultureInfo.InvariantCulture;
        var draft = new StringBuilder();

        void Line(string text)
        {
            Console.WriteLine(text);
            draft.AppendLine(text);
        }

        async Task Commits(List<Commit> commits)
        {
            foreach (var repo in commits.GroupBy(c => c.Repo))
            {
                var subjects = repo.Select(c => c.Subject).Distinct().ToList();
                if (writer is null || subjects.Count <= MaxCommitLines)
                {
                    foreach (var subject in subjects)
                        Line($"- {repo.Key}: {Writer.Sentence(subject)}");
                    continue;
                }

                Line($"{repo.Key}, condensed by the model from {subjects.Count} commits:");
                var list = string.Join('\n', subjects.Take(40).Select(s => "- " + s));
                var summary = await writer.AskAsync(Instructions, list, 200);
                Writer.WarnAboutNewNumbers(list, summary);
                draft.AppendLine(summary);
            }
        }

        Line($"# Standup, {today.ToString("dddd d MMMM", culture)}");

        Line(facts.Since == today.AddDays(-1) ? "\n## Yesterday" : $"\n## Since {facts.Since.ToString("dddd d MMM", culture)}");
        foreach (var note in facts.Before)
            Line("- " + Writer.Sentence(note));
        await Commits(facts.BeforeCommits);
        if (facts.Before.Count + facts.BeforeCommits.Count == 0)
            Line("- Nothing logged");

        Line("\n## Today");
        foreach (var note in facts.DoneToday)
            Line("- " + Writer.Sentence(note));
        await Commits(facts.TodayCommits);
        foreach (var plan in facts.Planned)
            Line("- Plan: " + Writer.Sentence(plan));
        if (facts.DoneToday.Count + facts.TodayCommits.Count + facts.Planned.Count == 0)
            Line("- Nothing logged");

        Line("\n## Blockers");
        foreach (var blocker in facts.Blockers.DefaultIfEmpty("None"))
            Line("- " + Writer.Sentence(blocker));

        Console.WriteLine($"\nSaved: {Drafts.Save($"standup-{today:yyyy-MM-dd}", draft.ToString())}");
    }

    private static DateOnly PreviousWorkingDay(DateOnly day)
    {
        do day = day.AddDays(-1);
        while (day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
        return day;
    }
}
