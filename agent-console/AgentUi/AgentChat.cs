using System.Runtime.CompilerServices;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace AgentUi;

/// <summary>The whole chat screen for a Microsoft Agent Framework agent, in one call.</summary>
public static class AgentChat
{
    /// <param name="agent">Your agent, built as usual.</param>
    /// <param name="name">The title on screen; the agent's own name if left out.</param>
    /// <param name="args">Your program's arguments, to support --theme NAME, --themes and --sample.</param>
    public static async Task ChatAsync(this AIAgent agent, string? name = null, string[]? args = null)
    {
        args ??= [];
        var at = Array.IndexOf(args, "--theme");
        var ui = AgentConsole.Create(preset: at >= 0 && at + 1 < args.Length ? args[at + 1] : null);
        if (args.Contains("--sample"))
        {
            ui.Sample();
            return;
        }
        if (args.Contains("--themes"))
        {
            ui.ShowThemes();
            return;
        }

        // Shows each tool the agent runs, without the agent having to.
        var shown = agent.AsBuilder()
            .Use(async (_, context, next, cancel) =>
            {
                var result = await next(context, cancel);
                ui.Tool(context.Function.Name, string.Join(", ", context.Arguments.Values), result?.ToString());
                return result;
            })
            .Build();
        var session = await shown.CreateSessionAsync();  // holds the conversation so far

        async IAsyncEnumerable<string> Reply(string question, [EnumeratorCancellation] CancellationToken cancel)
        {
            await foreach (var update in shown.RunStreamingAsync(question, session, cancellationToken: cancel))
                yield return update.Text;
        }

        await ui.RunChatAsync(new ChatAgent(
            name ?? agent.Name ?? "Agent",
            agent.GetService<ChatClientMetadata>()?.DefaultModelId ?? "not reported",
            Reply,
            async () => session = await shown.CreateSessionAsync(),
            agent.GetService<ChatOptions>()?.Tools?.Select(tool => tool.Name).ToList()));
    }
}
