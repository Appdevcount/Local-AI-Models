using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

namespace LocalAgents;

/// <summary>
/// The same agent built with Microsoft Agent Framework, which runs the tool loop itself.
/// OllamaSharp connects the framework to Ollama.
/// Unlike HandWrittenAgent, it does not rescue a tool call the model types as plain text.
/// </summary>
public sealed class FrameworkAgent(HttpClient http, Settings settings, Tools tools, ToolLog log)
{
    public async Task<string> RunAsync(string question)
    {
        using var ollama = new OllamaApiClient(http, settings.Model);

        using var client = new ChatClientBuilder((IChatClient)ollama)
            .UseFunctionInvocation(configure: invoker =>
            {
                invoker.MaximumIterationsPerRequest = Settings.MaxSteps;
                invoker.IncludeDetailedErrors = true;  // so the model can correct itself
                invoker.FunctionInvoker = async (context, cancellation) =>
                {
                    var result = await context.Function.InvokeAsync(context.Arguments, cancellation);
                    log(context.Function.Name,
                        string.Join(", ", context.Arguments.Select(a => $"{a.Key}={a.Value}")),
                        result?.ToString() ?? "");
                    return result;
                };
            })
            .Build();

        var options = new ChatOptions
        {
            Instructions = Settings.SystemPrompt,
            Tools = [.. tools.All()],
            Temperature = Settings.Temperature,
            Seed = settings.Seed,
            MaxOutputTokens = settings.MaxReplyTokens,
        };
        options.AddOllamaOption(OllamaOption.NumCtx, Settings.ContextTokens);
        options.AddOllamaOption(OllamaOption.Think, settings.Think);

        AIAgent agent = client.AsAIAgent(new ChatClientAgentOptions { ChatOptions = options });
        var response = await agent.RunAsync(question);

        var answer = response.Messages.LastOrDefault()?.Text.Trim();
        return string.IsNullOrEmpty(answer) ? "Stopped: the model gave no answer." : answer;
    }
}
