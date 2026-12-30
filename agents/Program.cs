using System.Text;
using LocalAgents;

const string Usage = """
    Ask:    dotnet run -- [--mode tools|json|framework] [--model NAME] [--folder PATH] [--think] "question"
    Score:  dotnet run -- test MODEL [MODEL...] [--mode NAME]... [--trials N] [--think] [--out FILE]
    """;

Console.OutputEncoding = Encoding.UTF8;

var words = new List<string>();
var modes = new List<string>();
string model = Settings.DefaultModel, folder = ".";
string? outFile = null;
var trials = 3;
var think = false;

try
{
    for (var i = 0; i < args.Length; i++)
    {
        string Value() => ++i < args.Length ? args[i] : throw new ArgumentException($"{args[i - 1]} needs a value");
        switch (args[i])
        {
            case "--mode": modes.Add(Value()); break;
            case "--model": model = Value(); break;
            case "--folder": folder = Value(); break;
            case "--trials": trials = int.Parse(Value()); break;
            case "--out": outFile = Value(); break;
            case "--think": think = true; break;
            case "-h" or "--help": Console.WriteLine(Usage); return 0;
            case var option when option.StartsWith("--"): throw new ArgumentException($"unknown option {option}");
            default: words.Add(args[i]); break;
        }
    }

    if (modes.Except(Agents.Modes).FirstOrDefault() is { } wrong)
        throw new ArgumentException($"unknown mode {wrong}");
    if (trials < 1)
        throw new ArgumentException("--trials must be at least 1");

    if (words is ["test", _, ..])
    {
        await Benchmark.RunAsync(words[1..], modes.Count > 0 ? modes : Agents.Modes, trials, think, outFile);
        return 0;
    }

    if (words.Count != 1)
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }

    if (!Directory.Exists(folder))
        throw new ArgumentException($"no such folder: {folder}");

    var answer = await Agents.AskAsync(modes.LastOrDefault("tools"), new Settings(model, think), new Tools(folder),
        words[0], (tool, arguments, result) =>
        {
            var preview = result.Length > 80 ? result[..80] + "..." : result;
            Console.WriteLine($"  -> {tool}({arguments}) = {preview.ReplaceLineEndings(" | ")}");
        });
    Console.WriteLine(answer);
    return 0;
}
catch (HttpRequestException error) when (error.StatusCode is null)
{
    Console.Error.WriteLine("Cannot reach Ollama. Start the Ollama app and try again.");
    return 1;
}
catch (HttpRequestException error) when (error.StatusCode == System.Net.HttpStatusCode.NotFound)
{
    Console.Error.WriteLine($"Ollama error: is the model '{model}' downloaded? Check with: ollama list");
    return 1;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
