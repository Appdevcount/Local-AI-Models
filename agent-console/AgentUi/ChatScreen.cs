using System.Diagnostics;
using System.Net;

namespace AgentUi;

/// <summary>What the chat screen needs from an agent. It works with any agent library.</summary>
/// <param name="Reply">Takes what you typed and returns the reply piece by piece.</param>
/// <param name="NewConversation">Makes the agent forget the conversation so far.</param>
/// <param name="Tools">What the agent can do, shown on the opening screen.</param>
public sealed record ChatAgent(
    string Name,
    string Model,
    Func<string, CancellationToken, IAsyncEnumerable<string>> Reply,
    Func<Task> NewConversation,
    IReadOnlyList<string>? Tools = null);

/// <summary>The same chat screen for every agent: prompt, streamed reply and slash commands.</summary>
public static class ChatScreen
{
    private static readonly string[][] Commands =
    [
        ["/theme", "Pick a theme (or /theme nord)"],
        ["/themes", "Compare every theme side by side"],
        ["/reload", "Apply your edits to theme.json"],
        ["/sample", "Show every screen element in the current theme"],
        ["/clear", "Start a new conversation"],
        ["/help", "Show this list"],
        ["/exit", "Leave"],
    ];

    public static async Task RunChatAsync(this AgentConsole ui, ChatAgent agent)
    {
        Welcome(ui, agent);

        while (ui.ReadPrompt()?.Trim() is { } input)  // null = end of input
        {
            if (input.Length == 0)
                continue;
            if (!input.StartsWith('/'))
            {
                await ReplyAsync(ui, agent, input);
                continue;
            }

            var words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            switch (words[0].ToLowerInvariant())
            {
                case "/exit" or "/quit":
                    return;
                case "/help":
                    ui.Table(["Command", "Does"], Commands);
                    break;
                case "/themes":
                    ui.ShowThemes();
                    ui.Info($"Switch with /theme NAME. Add your own in {ui.ThemePath}");
                    break;
                case "/theme":
                    var preset = words.Length > 1 ? words[1] : ui.ChooseTheme();
                    if (preset is not null && ui.UsePreset(preset))
                    {
                        Welcome(ui, agent);  // so the new look shows at once
                        ui.Success($"Theme {ui.Theme.Preset} saved in {ui.ThemePath}");
                        if (ui.Theme.Background == "light")
                            ui.Info("This theme is for a light terminal background. If it is hard to read, " +
                                    $"set your terminal's background to #{ui.Theme.TerminalBackground.ToHex()} or pick a dark theme.");
                    }
                    else
                        ui.Warn($"Choose one of: {string.Join(", ", ui.Themes.Select(t => t.Preset))}");
                    break;
                case "/reload":
                    ui.Reload();
                    ui.Success($"Reloaded {ui.ThemePath}");
                    break;
                case "/sample":
                    ui.Sample();
                    break;
                case "/clear":
                    await agent.NewConversation();
                    ui.Success("New conversation.");
                    break;
                default:
                    ui.Warn($"Unknown command {words[0]}. Type /help.");
                    break;
            }
        }
    }

    private static void Welcome(AgentConsole ui, ChatAgent agent)
    {
        var facts = new List<(string, string)> { ("model", agent.Model) };
        if (agent.Tools is { Count: > 0 })
            facts.Add(("tools", string.Join(", ", agent.Tools)));
        facts.Add(("theme", ui.Theme.Preset));
        ui.Header(agent.Name, facts, "Type a question, or /help. Ctrl+C stops a reply.");
    }

    private static async Task ReplyAsync(AgentConsole ui, ChatAgent agent, string input)
    {
        using var cancel = new CancellationTokenSource();
        ConsoleCancelEventHandler stop = (_, e) =>
        {
            e.Cancel = true;  // stop the reply, not the program
            cancel.Cancel();
        };
        Console.CancelKeyPress += stop;
        var watch = Stopwatch.StartNew();
        try
        {
            var reply = await ui.StreamAsync(agent.Reply(input, cancel.Token), cancel.Token, agent.Name);
            if (cancel.IsCancellationRequested)  // some libraries end the reply without throwing
                ui.Warn("Stopped.");
            else if (reply.Length == 0)
                ui.Warn("The model gave no answer.");
            else
                ui.Timing(watch.Elapsed, reply.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length);
        }
        catch (Exception) when (cancel.IsCancellationRequested)
        {
            ui.Warn("Stopped.");
        }
        catch (HttpRequestException error) when (error.StatusCode is null)
        {
            ui.Error("Cannot reach Ollama. Start the Ollama app and try again.");
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.NotFound)
        {
            ui.Error($"Ollama does not have the model {agent.Model}. Check the name with: ollama list");
        }
        catch (HttpRequestException error) when (error.StatusCode == HttpStatusCode.InternalServerError)
        {
            // Seen when a small model writes a tool call that Ollama cannot read.
            ui.Error("Ollama could not read the model's reply. Ask again, or try a bigger model with --model.");
        }
        catch (Exception error)
        {
            ui.Error(error.Message);
        }
        finally
        {
            Console.CancelKeyPress -= stop;
        }
    }
}
