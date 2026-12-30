using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

namespace DailyAssistant;

/// <summary>
/// The Microsoft Agent Framework agent that does the wording, on a local Ollama model.
/// Used only with --ai: small models add claims of their own, so read what it writes.
/// To use another model provider, change only the IChatClient created here.
/// </summary>
public sealed partial class Writer : IDisposable
{
    private const int ContextTokens = 4096;

    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:11434"),
        Timeout = TimeSpan.FromMinutes(10),
    };
    private readonly OllamaApiClient _ollama;

    public Writer(string model) => _ollama = new OllamaApiClient(_http, model);

    /// <summary>Runs the agent once, printing the reply as it arrives.</summary>
    public async Task<string> AskAsync(string instructions, string input, int maxTokens)
    {
        var options = new ChatOptions { Instructions = instructions, Temperature = 0.2f, MaxOutputTokens = maxTokens };
        options.AddOllamaOption(OllamaOption.NumCtx, ContextTokens);
        options.AddOllamaOption(OllamaOption.Think, false);

        AIAgent agent = ((IChatClient)_ollama).AsAIAgent(new ChatClientAgentOptions { ChatOptions = options });

        var text = new StringBuilder();
        await foreach (var update in agent.RunStreamingAsync(input))
        {
            Console.Write(update.Text);
            text.Append(update.Text);
        }
        Console.WriteLine();
        return text.ToString().Trim();
    }

    /// <summary>Capital letter at the start, full stop at the end.</summary>
    public static string Sentence(string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return text;
        text = char.ToUpperInvariant(text[0]) + text[1..];
        return text[^1] is '.' or '!' or '?' ? text : text + ".";
    }

    /// <summary>Catches made-up figures written as digits. It cannot catch made-up claims.</summary>
    public static void WarnAboutNewNumbers(string source, string reply)
    {
        var known = Numbers().Matches(source).Select(m => m.Value).ToHashSet();
        var added = Numbers().Matches(reply).Select(m => m.Value).Where(n => !known.Contains(n)).Distinct().ToList();
        if (added.Count > 0)
            Console.WriteLine($"  !! These numbers are not in the source: {string.Join(", ", added)}");
    }

    [GeneratedRegex(@"\d+(?:[.,]\d+)*")]
    private static partial Regex Numbers();

    public void Dispose()
    {
        _ollama.Dispose();
        _http.Dispose();
    }
}
