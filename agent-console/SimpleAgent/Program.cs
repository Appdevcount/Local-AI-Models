// A small chat agent with two tools (date/time and calculator). Everything on screen goes through AgentUi.
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using AgentUi;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

var ui = AgentConsole.Create();
var model = "qwen3.5:0.8b-q8_0";

switch (args)
{
    case []: break;
    case ["--sample"]: ui.Sample(); return 0;
    case ["--model", var name]: model = name; break;
    default: ui.Info("Usage: dotnet run -- [--model NAME] [--sample]"); return 2;
}

using var http = new HttpClient
{
    BaseAddress = new Uri("http://127.0.0.1:11434"),
    Timeout = TimeSpan.FromMinutes(10),
};
using var ollama = new OllamaApiClient(http, model);
using var client = new ChatClientBuilder((IChatClient)ollama)
    .UseFunctionInvocation(configure: invoker =>
    {
        invoker.MaximumIterationsPerRequest = 6;
        invoker.FunctionInvoker = async (context, cancellation) =>
        {
            var result = await context.Function.InvokeAsync(context.Arguments, cancellation);
            ui.Tool(context.Function.Name, result: result?.ToString());
            return result;
        };
    })
    .Build();

var options = new ChatOptions
{
    // Tested wording: asking for "no Markdown" here stopped the small model using its tools.
    Instructions = "You are a helpful, brief assistant. Use a tool when you need the date, the time " +
                   "or a calculation. Answer everything else from what you know. Remember what the user tells you.",
    Tools =
    [
        AIFunctionFactory.Create(GetDateTime, "get_date_time"),
        AIFunctionFactory.Create(Calculate, "calculator"),
    ],
    Temperature = 0.2f,
    MaxOutputTokens = 512,
};
options.AddOllamaOption(OllamaOption.NumCtx, 4096);
options.AddOllamaOption(OllamaOption.Think, false);

AIAgent agent = client.AsAIAgent(new ChatClientAgentOptions { ChatOptions = options });
var session = await agent.CreateSessionAsync();  // holds the conversation so far

async IAsyncEnumerable<string> Reply(string question, [EnumeratorCancellation] CancellationToken cancel)
{
    await foreach (var update in agent.RunStreamingAsync(question, session, cancellationToken: cancel))
        yield return update.Text;
}

await ui.RunChatAsync(new ChatAgent("Simple Agent", model, Reply,
    async () => session = await agent.CreateSessionAsync()));
return 0;

[Description("Get today's date and the current time.")]
static string GetDateTime() => DateTime.Now.ToString("yyyy-MM-dd (dddd), HH:mm", CultureInfo.InvariantCulture);

[Description("Do arithmetic. Use it for every calculation.")]
static string Calculate([Description("Arithmetic only, for example (12+30)*4")] string expression)
{
    // Only digits and operators get through, so text from the model cannot do anything else.
    if (!Regex.IsMatch(expression, @"^[0-9+\-*/(). ]{1,200}$"))
        return "Error: only numbers and + - * / ( ) are allowed";
    try
    {
        // Whole numbers are made decimal, so large products do not overflow and 7/2 gives 3.5.
        var decimals = Regex.Replace(expression, @"\d*\.?\d+", n => n.Value.Contains('.') ? n.Value : n.Value + ".0");
        var result = Convert.ToDecimal(new DataTable().Compute(decimals, null), CultureInfo.InvariantCulture);
        return result.ToString("0.##########", CultureInfo.InvariantCulture);
    }
    catch (Exception error) when (error is InvalidExpressionException or SyntaxErrorException
                                      or ArithmeticException or InvalidCastException)
    {
        return $"Error: {error.Message}";
    }
}
