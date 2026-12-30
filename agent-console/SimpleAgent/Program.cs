// A small chat agent with two tools. The whole console comes from one call: agent.ChatAsync.
using System.ComponentModel;
using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using AgentUi;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaSharp.Models;

var at = Array.IndexOf(args, "--model");
var model = at >= 0 && at + 1 < args.Length ? args[at + 1] : "qwen3.5:0.8b-q8_0";
var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:11434"), Timeout = TimeSpan.FromMinutes(10) };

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

AIAgent agent = new OllamaApiClient(http, model).AsAIAgent(new ChatClientAgentOptions { ChatOptions = options });

await agent.ChatAsync("Simple Agent", args);  // the only line the console needs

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
