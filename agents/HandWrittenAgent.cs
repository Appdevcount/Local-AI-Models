using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace LocalAgents;

/// <summary>
/// The agent loop written out by hand against Ollama's REST API, in two styles:
/// "tools" uses Ollama's tool calling, "json" forces each reply into a small JSON shape.
/// </summary>
public sealed class HandWrittenAgent(HttpClient http, Settings settings, Tools tools, ToolLog log)
{
    private const string StepLimit = "Stopped: step limit reached without an answer.";

    private readonly Dictionary<string, AIFunction> _tools = tools.All().ToDictionary(t => t.Name);

    // ------------------------------------------------------------- mode 1: tools
    public async Task<string> RunWithToolsAsync(string question)
    {
        var messages = Start(Settings.SystemPrompt, question);
        var seen = new HashSet<string>();

        for (var step = 0; step < Settings.MaxSteps; step++)
        {
            var message = await ChatAsync(messages, "tools", ToolSchemas());
            var content = message["content"]?.GetValue<string>() ?? "";

            if (message["tool_calls"] is not JsonArray { Count: > 0 } calls)
            {
                if (CallWrittenAsText(content) is not { } written)
                    return content.Trim();
                calls = [written];
                message = new JsonObject
                {
                    ["role"] = "assistant",
                    ["content"] = "",
                    ["tool_calls"] = calls.DeepClone(),
                };
            }

            messages.Add(message.DeepClone());
            foreach (var call in calls)
            {
                var name = call!["function"]!["name"]!.GetValue<string>();
                var arguments = call["function"]!["arguments"] as JsonObject ?? [];
                var result = await RunToolAsync(name, arguments);
                if (!seen.Add(name + arguments.ToJsonString()))
                    result += "\n(You already made this call. Answer the user now.)";
                log(name, arguments.ToJsonString(), result);
                messages.Add(new JsonObject { ["role"] = "tool", ["tool_name"] = name, ["content"] = result });
            }
        }
        return StepLimit;
    }

    private JsonArray ToolSchemas() => new(_tools.Values.Select(t => (JsonNode)new JsonObject
    {
        ["type"] = "function",
        ["function"] = new JsonObject
        {
            ["name"] = t.Name,
            ["description"] = t.Description,
            ["parameters"] = JsonNode.Parse(t.JsonSchema.GetRawText()),
        },
    }).ToArray());

    /// <summary>Some small models type the tool call as JSON instead of using tool_calls.</summary>
    private JsonObject? CallWrittenAsText(string content)
    {
        foreach (var wrapper in (string[])["<tool_call>", "</tool_call>", "<tools>", "</tools>", "```json", "```"])
            content = content.Replace(wrapper, "");

        if (TryParseObject(content) is not { } data
            || data["name"] is not JsonValue value
            || !value.TryGetValue<string>(out var name)
            || !_tools.ContainsKey(name))
            return null;

        return new JsonObject
        {
            ["function"] = new JsonObject
            {
                ["name"] = name,
                ["arguments"] = data["arguments"]?.DeepClone() ?? new JsonObject(),
            },
        };
    }

    // ------------------------------------------------------------- mode 2: JSON
    public async Task<string> RunWithJsonAsync(string question)
    {
        var schema = new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["action"] = new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray([.. _tools.Keys.Append("final_answer").Select(n => (JsonNode)n)]),
                },
                ["input"] = new JsonObject { ["type"] = "string" },
            },
            ["required"] = new JsonArray("action", "input"),
        };
        var messages = Start(JsonSystemPrompt(), question);
        var seen = new HashSet<string>();

        for (var step = 0; step < Settings.MaxSteps; step++)
        {
            var content = (await ChatAsync(messages, "format", schema.DeepClone()))["content"]?.GetValue<string>() ?? "";
            if (TryParseObject(content) is not { } reply
                || reply["action"]?.ToString() is not { } action
                || reply["input"]?.ToString() is not { } input)
                return content.Trim();  // the model did not follow the format

            if (action == "final_answer")
                return input.Trim();

            var arguments = new JsonObject();
            if (_tools.TryGetValue(action, out var tool))
                foreach (var parameter in Parameters(tool))
                    arguments[parameter.Name] = input;

            var result = await RunToolAsync(action, arguments);
            if (!seen.Add(action + input))
                result += "\n(You already did this. Use final_answer now.)";
            log(action, input, result);
            messages.Add(new JsonObject { ["role"] = "assistant", ["content"] = content });
            messages.Add(new JsonObject { ["role"] = "user", ["content"] = $"Result of {action}:\n{result}" });
        }
        return StepLimit;
    }

    private string JsonSystemPrompt()
    {
        var actions = _tools.Values.Select(t =>
        {
            var hint = string.Join("; ", Parameters(t).Select(p => p.Value.GetProperty("description").GetString()));
            return $"- {t.Name}: {t.Description} input: {(hint.Length == 0 ? "leave empty" : hint)}";
        });
        return "You are a helpful assistant that works in steps. Reply with one JSON " +
               "object: {\"action\": \"...\", \"input\": \"...\"}\n" +
               "Actions:\n" + string.Join('\n', actions) +
               "\n- final_answer: Reply to the user. input: your full answer\n" +
               "Use a tool only when you need it. Never guess what is in a file. " +
               "After you get the result you need, use final_answer.";
    }

    private static IEnumerable<JsonProperty> Parameters(AIFunction tool) =>
        tool.JsonSchema.TryGetProperty("properties", out var properties) ? properties.EnumerateObject() : [];

    // ------------------------------------------------------------- shared
    private static JsonArray Start(string system, string question) =>
    [
        new JsonObject { ["role"] = "system", ["content"] = system },
        new JsonObject { ["role"] = "user", ["content"] = question },
    ];

    private static JsonObject? TryParseObject(string text)
    {
        try { return JsonNode.Parse(text.Trim()) as JsonObject; }
        catch (JsonException) { return null; }
    }

    /// <summary>Errors go back to the model as text so it can try again.</summary>
    private async Task<string> RunToolAsync(string name, JsonObject arguments)
    {
        if (!_tools.TryGetValue(name, out var tool))
            return $"Error: there is no tool called {name}. Tools: {string.Join(", ", _tools.Keys)}";
        try
        {
            var values = arguments.ToDictionary(a => a.Key, a => (object?)a.Value?.DeepClone());
            return (await tool.InvokeAsync(new AIFunctionArguments(values)))?.ToString() ?? "";
        }
        catch (Exception error)
        {
            return $"Error: {error.Message}";
        }
    }

    /// <summary>One request to /api/chat. Returns the reply message.</summary>
    private async Task<JsonObject> ChatAsync(JsonArray messages, string extraName, JsonNode extra)
    {
        var body = new JsonObject
        {
            ["model"] = settings.Model,
            ["messages"] = messages.DeepClone(),
            ["stream"] = false,
            ["think"] = settings.Think,
            ["keep_alive"] = Settings.KeepAlive,
            ["options"] = new JsonObject
            {
                ["temperature"] = Settings.Temperature,
                ["num_ctx"] = Settings.ContextTokens,
                ["num_predict"] = settings.MaxReplyTokens,
                ["seed"] = settings.Seed,
            },
            [extraName] = extra,
        };

        using var response = await http.PostAsJsonAsync("/api/chat", body);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"Ollama error: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<JsonObject>())!["message"]!.AsObject();
    }
}
