using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace DailyAssistant;

public sealed record Commit(DateOnly Day, string Repo, string Subject);

/// <summary>Reads your own commit messages. It never changes a repository.</summary>
public static class Git
{
    public static IReadOnlyList<Commit> MyCommits(IEnumerable<string> repos, DateOnly since)
    {
        var commits = new List<Commit>();
        foreach (var repo in repos)
        {
            try
            {
                var email = Run(repo, "config", "user.email").Trim();
                if (email.Length == 0)
                    throw new InvalidOperationException("git user.email is not set");

                var log = Run(repo, "log", "--branches", "--no-merges", "--fixed-strings", $"--author={email}",
                    $"--since={since:yyyy-MM-dd}T00:00:00", "--date=short", "--pretty=format:%cd%x09%s");
                var name = new DirectoryInfo(repo).Name;
                foreach (var line in log.Split('\n', StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = line.Split('\t', 2);
                    commits.Add(new Commit(DateOnly.ParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture),
                        name, parts[1].Trim()));
                }
            }
            catch (Exception error)
            {
                Console.Error.WriteLine($"Skipped repository {repo}: {error.Message}");
            }
        }
        return commits;
    }

    private static string Run(string repo, params string[] arguments)
    {
        var start = new ProcessStartInfo("git")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        foreach (var argument in (string[])["-C", repo, .. arguments])
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var errors = process.StandardError.ReadToEndAsync();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 ? output : throw new InvalidOperationException(errors.Result.Trim());
    }
}
