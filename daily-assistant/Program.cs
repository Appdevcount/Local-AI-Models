using System.Globalization;
using System.Text;
using DailyAssistant;

const string Usage = """
    daily log "done: ..."         add a note (done, next, plan, decision, win, risk, blocker, ask)
    daily log                     show this week's notes
    daily standup                 yesterday, today and blockers
    daily update                  weekly engagement update  [--last] [--status green|amber|red]
    daily radar                   tech news for you         [--days 7] [--top 8] [--all]
    daily config                  show where your settings and notes are

    standup, update, radar:  [--ai  add the local model's wording]  [--model NAME  (implies --ai)]
    log also takes: --date yyyy-MM-dd
    """;

Console.OutputEncoding = Encoding.UTF8;

var words = new List<string>();
string? model = null, status = null;
DateOnly? date = null;
int days = 7, top = 8;
bool ai = false, last = false, all = false;

try
{
    for (var i = 0; i < args.Length; i++)
    {
        string Value() => ++i < args.Length ? args[i] : throw new ArgumentException($"{args[i - 1]} needs a value");
        int Positive() => int.TryParse(Value(), out var n) && n > 0 ? n : throw new ArgumentException($"{args[i - 1]} needs a number above 0");
        switch (args[i])
        {
            case "--model": model = Value(); ai = true; break;
            case "--status": status = Value(); break;
            case "--date": date = DateOnly.ParseExact(Value(), "yyyy-MM-dd", CultureInfo.InvariantCulture); break;
            case "--days": days = Positive(); break;
            case "--top": top = Positive(); break;
            case "--ai": ai = true; break;
            case "--last": last = true; break;
            case "--all": all = true; break;
            case "-h" or "--help": Console.WriteLine(Usage); return 0;
            case var option when option.StartsWith("--"): throw new ArgumentException($"unknown option {option}");
            default: words.Add(args[i]); break;
        }
    }

    if (status is not null && status.ToLowerInvariant() is not ("green" or "amber" or "red"))
        throw new ArgumentException("--status must be green, amber or red");

    var config = Config.Load();
    var today = DateOnly.FromDateTime(DateTime.Now);
    Writer? NewWriter() => ai ? new Writer(model ?? config.Model) : null;

    switch (words.FirstOrDefault())
    {
        case "log" when words.Count > 1:
            var entry = DayLog.Add(string.Join(' ', words.Skip(1)), date);
            Console.WriteLine($"Noted ({entry.Kind}, {entry.Day:yyyy-MM-dd}): {entry.Text}");
            break;

        case "log":
            var monday = LeadershipUpdate.WeekStart(today);
            foreach (var note in DayLog.Read().Where(e => e.Day >= monday).OrderBy(e => e.At))
                Console.WriteLine($"{note.At:ddd dd MMM HH:mm}  {note.Kind,-8}  {note.Text}");
            Console.WriteLine($"\nAll notes: {DayLog.FilePath}");
            break;

        case "standup":
            using (var writer = NewWriter())
                await Standup.RunAsync(config, writer, today);
            break;

        case "update":
            using (var writer = NewWriter())
                await LeadershipUpdate.RunAsync(config, writer, last ? today.AddDays(-7) : today, status);
            break;

        case "radar":
            using (var writer = NewWriter())
                await TechRadar.RunAsync(config, writer, days, top, all);
            break;

        case "config":
            Console.WriteLine($"Settings: {Config.FilePath}\nNotes:    {DayLog.FilePath}\nDrafts:   {Path.Combine(Config.Folder, "drafts")}");
            break;

        default:
            Console.WriteLine(Usage);
            return words.Count == 0 ? 0 : 2;
    }
    return 0;
}
catch (HttpRequestException error) when (error.StatusCode is null)
{
    Console.Error.WriteLine("\nCannot reach Ollama. Start the Ollama app, or leave out --ai.");
    return 1;
}
catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
{
    Console.Error.WriteLine("\nOllama does not have that model. Check the name with: ollama list");
    return 1;
}
catch (Exception error)
{
    Console.Error.WriteLine($"\n{error.Message}");
    return 1;
}
