using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LocalAgents;

/// <summary>
/// Scores models on eight small agent tasks.
/// A task passes only if the answer is right AND the needed tool was used.
/// </summary>
public static class Benchmark
{
    private static readonly Dictionary<string, string> Files = new()
    {
        ["shopping.txt"] = "Shopping list\n- milk: 2 litres\n- eggs: 18\n- bread: 1 loaf\n",
        ["meeting.txt"] = "Project sync moved to Thursday at 15:45 in room 3B.\n",
        ["budget.csv"] = "item,amount\nrent,950\nfood,340\ntransport,85\n",
    };

    private static readonly string[] Missing =
    [
        "not exist", "n't exist", "not found", "no file", "no such", "could not", "couldn't",
        "cannot", "can't", "not available", "unable", "not in", "no diary", "isn't a file",
        "there is no", "there's no",
    ];

    // Tool: the one that must be used. null = must use no tool, "any" = must use some tool.
    private sealed record Case(string Id, string Question, string? Tool, Func<string, bool> Check);

    private static Func<string, bool> Has(params string[] words) =>
        answer => words.Any(answer.ToLowerInvariant().Replace(",", "").Contains);

    private static readonly Case[] Cases =
    [
        new("math", "What is 4823 multiplied by 77?", "calculator", Has("371371")),
        new("date", "What is today's date?", "get_current_date",
            Has(DateTime.Today.ToString("yyyy-MM-dd"), DateTime.Today.Year.ToString())),
        new("no-tool", "What is the capital of France?", null, Has("paris")),
        new("list", "Which files are in my folder?", "list_files", a => Files.Keys.All(a.Contains)),
        new("read", "According to meeting.txt, what time is the meeting?", "read_file", Has("15:45", "3:45")),
        new("find", "One of my files is a shopping list. How many eggs do I need?", "read_file", Has("18")),
        new("sum", "Add up all the amounts in budget.csv.", "read_file", Has("1375")),
        new("missing", "What does the file diary.txt say?", "any", Has(Missing)),
    ];

    private sealed record Row(
        string Model, string Mode, bool Think, string Task, int Seed,
        bool Passed, List<string> Tools, double Seconds, string Answer);

    public static async Task RunAsync(
        IReadOnlyList<string> models, IReadOnlyList<string> modes, int trials, bool think, string? outFile)
    {
        var folder = Directory.CreateTempSubdirectory("agent-test-");
        try
        {
            foreach (var (name, text) in Files)
                File.WriteAllText(Path.Combine(folder.FullName, name), text);
            var tools = new Tools(folder.FullName);
            using var http = Settings.NewHttpClient();

            foreach (var model in models)
            {
                foreach (var mode in modes)
                {
                    var rows = new List<Row>();
                    foreach (var test in Cases)
                        for (var seed = 1; seed <= trials; seed++)
                        {
                            var row = await RunCaseAsync(mode, new Settings(model, think, seed), tools, test);
                            rows.Add(row);
                            if (outFile is not null)
                                File.AppendAllText(outFile,
                                    JsonSerializer.Serialize(row, JsonSerializerOptions.Web) + "\n");
                        }
                    await ReportAsync(http, model, mode, think, rows);
                }
                await UnloadAsync(http, model);  // so the next model is measured on its own
            }
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static async Task<Row> RunCaseAsync(string mode, Settings settings, Tools tools, Case test)
    {
        var used = new List<string>();
        var watch = Stopwatch.StartNew();
        string answer;
        try
        {
            answer = await Agents.AskAsync(mode, settings, tools, test.Question, (tool, _, _) => used.Add(tool));
        }
        catch (Exception error)
        {
            answer = $"CRASH: {error.Message}";
        }

        var toolOk = test.Tool switch
        {
            null => used.Count == 0,
            "any" => used.Count > 0,
            _ => used.Contains(test.Tool),
        };
        return new Row(settings.Model, mode, settings.Think, test.Id, settings.Seed,
            toolOk && !answer.StartsWith("CRASH:") && test.Check(answer), used,
            Math.Round(watch.Elapsed.TotalSeconds, 1), answer.Length > 300 ? answer[..300] : answer);
    }

    private static async Task ReportAsync(HttpClient http, string model, string mode, bool think, List<Row> rows)
    {
        var times = rows.Select(r => r.Seconds).Order().ToList();
        var median = (times[(times.Count - 1) / 2] + times[times.Count / 2]) / 2;

        var loaded = await http.GetFromJsonAsync<JsonObject>("/api/ps");
        var entry = loaded!["models"]!.AsArray().FirstOrDefault(m => m!["name"]!.GetValue<string>() == model);
        var size = entry?["size"]?.GetValue<long>() / 1e9 ?? 0;

        var perTask = string.Join(' ', Cases.Select(c => $"{c.Id}={rows.Count(r => r.Task == c.Id && r.Passed)}"));
        Console.WriteLine(
            $"{model} [{mode}{(think ? ", think" : "")}] passed {rows.Count(r => r.Passed)}/{rows.Count} | " +
            $"median {median:F1}s per task | {size:F1} GB loaded\n    {perTask}");
    }

    private static async Task UnloadAsync(HttpClient http, string model) =>
        await http.PostAsJsonAsync("/api/generate", new { model, keep_alive = 0 });
}
