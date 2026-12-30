# Shared console look for agents

Built and tested on this PC: 2026-12-30. The code is in [agent-console/](agent-console/).

- **`AgentUi`**: a library that any C# agent imports to get the same screen, colours and interactions.
- **`SimpleAgent`**: a new chat agent that uses it. It has two tools: date/time and a calculator.

Your other agents are unchanged.

## Run it

Ollama must be running.

```powershell
cd "E:\repos\Local AI Models\agent-console"
dotnet run --project SimpleAgent
```

| Other ways to start | Does |
| --- | --- |
| `dotnet run --project SimpleAgent -- --model qwen3.5:2b-q4_K_M` | Uses the bigger model |
| `dotnet run --project SimpleAgent -- --sample` | Shows every screen element and exits |

## Try these, in order

Type each line at the `❯` prompt:

```text
What is today's date?
What is 4823 multiplied by 77?
My name is Sam. Please remember it.
What is my name?
/sample
/theme
Tell me a long story about a lighthouse keeper, at least 300 words.     (press Ctrl+C while it writes)
/clear
/help
/exit
```

## Sample output

From a run on this PC with the default model. Colours are not shown here.

```text
╭─Simple Agent─────────────────────────────────────────────────╮
│ model: qwen3.5:0.8b-q8_0                                     │
│ Type a question, or /help. Ctrl+C stops a reply.             │
╰──────────────────────────────────────────────────────────────╯

❯ What is today's date?
  ● get_date_time  → 2026-12-30 (Wednesday), 14:00

  Today's date is **December 30, 2026** at **2:00 PM**.
  3.0 s

❯ What is 4823 multiplied by 77?
  ● calculator  → 371371

  The result of multiplying 4823 by 77 is **371,371**.
  3.6 s

❯ My name is Sam. Please remember it.

  I am Sam. How can I help you today?
  0.9 s

❯ What is my name?

  You are Sam.
  0.5 s
```

The small model mixes up "you" and "I", as above. `qwen3.5:2b-q4_K_M` got it right:

```text
❯ My name is Sam. Please remember it.

  I have noted that your name is Sam. How else can I assist you?
  1.4 s

❯ What is my name?

  Your name is Sam.
  0.7 s
```

Its first reply took 20 s, which included loading the model.

`/sample` shows every element:

```text
╭─Sample screen────────────────────────────────────────────────╮
│ preset: ember                                                │
│ Every element an agent can show                              │
╰──────────────────────────────────────────────────────────────╯

── Yesterday ─────────────────────────────────────────────────
  • Reviewed the integration design.
  • A commit called "[WIP] fix" shows as written.
  ● read_file  name=shopping.txt  → milk, eggs, bread

  This is how an answer looks. Long text wraps between words and stays indented, so it is easy to
  tell apart from the tool lines and messages around it.
╭──────────────┬───────────────╮
│ Model        │ Writing speed │
├──────────────┼───────────────┤
│ qwen3.5:0.8b │ 18 tokens/s   │
│ qwen3.5:2b   │ 11 tokens/s   │
╰──────────────┴───────────────╯
  ✓ Saved the draft.
  ▲ These numbers are not in the source: 73%
  ✗ Cannot reach Ollama.
  3.4 s
```

`/theme` opens a menu: move with the arrow keys and press Enter.

```text
❯ /theme
  ✓ Theme is now ember, saved in C:\Users\User\.agent-ui\theme.json
```

Ctrl+C stops a reply and keeps the program open:

```text
❯ Tell me a long story about a lighthouse keeper, at least 300 words.

  The world outside the glass tower of Lighthouse Keeper's Cove was a place of stark contrast and
  quiet wonder. For years, it had been my
  ▲ Stopped.
```

## Change the look

One file sets the look of every agent that uses the library: `C:\Users\User\.agent-ui\theme.json`. It is created on the first run.

```powershell
notepad "$env:USERPROFILE\.agent-ui\theme.json"
```

```jsonc
{
  "preset": "midnight",     // midnight, ember, light or plain
  "colors": {},             // e.g. { "accent": "#00D7AF" }
  "symbols": "unicode",     // or "ascii" if you see empty boxes
  "spinner": true,
  "showToolCalls": true,
  "showTiming": true
}
```

| Colour name | Used for |
| --- | --- |
| `accent` | Borders, tool names, menu selection |
| `prompt` | The `❯` prompt |
| `text` | Answers and bullets (the terminal's own colour unless set) |
| `muted` | Timing and details |
| `success`, `warning`, `error` | The three message types |

After editing, type `/reload`. A program cannot change the font or its size; set that in your terminal's settings.

For plain text with no colour, set the `NO_COLOR` environment variable. Piped or redirected output is plain automatically.

## How it is built

| File | What it holds |
| --- | --- |
| [AgentUi/Theme.cs](agent-console/AgentUi/Theme.cs) | Presets, and reading the theme file |
| [AgentUi/AgentConsole.cs](agent-console/AgentUi/AgentConsole.cs) | The one class agents call to show text and ask for input |
| [AgentUi/ChatScreen.cs](agent-console/AgentUi/ChatScreen.cs) | Prompt, streamed replies, slash commands, Ctrl+C |
| [SimpleAgent/Program.cs](agent-console/SimpleAgent/Program.cs) | The agent: model, tools and two calls into the library |

The library uses [Spectre.Console](https://spectreconsole.net) 0.58.0 and knows nothing about models, so it works with any agent. Text from models, files and feeds is shown as written, with control characters removed.

### Use it in another agent

1. Add the reference to the agent's `.csproj` (path as seen from `agents/` or `daily-assistant/`):

   ```xml
   <ProjectReference Include="..\agent-console\AgentUi\AgentUi.csproj" />
   ```

2. Show things through it:

   ```csharp
   using AgentUi;

   var ui = AgentConsole.Create();
   ui.Header("My agent", "model: qwen3.5:0.8b-q8_0");
   ui.Tool("read_file", result: "milk, eggs");
   ui.Answer("You need 18 eggs.");
   ```

3. For a chat screen, hand it two functions:

   ```csharp
   await ui.RunChatAsync(new ChatAgent("My agent", model, Reply, NewConversation));
   ```

Also available: `Section`, `Bullet`, `Info`, `Success`, `Warn`, `Error`, `Table`, `Timing`, `StreamAsync`, `Ask` and `Choose`.

## Rolling it out to your other agents (not done yet)

| Agent | Change |
| --- | --- |
| Daily assistant | Headings, bullets and warnings go through `ui`; `--ai` text uses `StreamAsync`; the summary question uses `Ask`. Saved drafts stay plain Markdown |
| Question agent | Tool calls use `ui.Tool`, answers `ui.Answer`, benchmark results `ui.Table`; a chat screen when run without a question |

## What testing showed

Small samples (4 or 5 tries each), so treat them as pointers. Default model `qwen3.5:0.8b-q8_0`:

- A disk-space tool failed every time, under two names: the model wrote a broken tool call and Ollama returned error 500. A calculator worked 4 of 4, so the agent has that instead.
- Adding "no Markdown" to the instructions stopped it calling the date tool (0 of 5). So the instructions don't ask for that, and Markdown marks such as `**bold**` show as typed.
- The chat keeps the conversation until `/clear` or exit. The model reads at most 4,096 tokens, so a long chat loses its oldest part.
