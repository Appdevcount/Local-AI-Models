# Shared console look for agents

Built and tested on this PC: 2026-12-30. The code is in [agent-console/](agent-console/).

- **`AgentUi`**: a library that gives any C# agent the same colours, themes and chat screen.
- **`SimpleAgent`**: a chat agent that uses it. It has two tools: date/time and a calculator.
- Your [question agent](agents/) and [daily assistant](daily-assistant/) use it too, with one added line each.

## Add it to an agent: one line

**Any console program.** Add this to its `.csproj`. No code changes. Delete the line to remove the look.

```xml
<Import Project="..\agent-console\UseAgentUi.props" />
```

Its ordinary `Console.WriteLine` output is then coloured: `#` headings, `-` bullets, `->` tool lines, `Saved:` lines, warnings and errors. Piped output, saved files and `NO_COLOR` are left exactly as they were.

**A chat agent** built with Microsoft Agent Framework. Reference `AgentUi` and make one call:

```csharp
await agent.ChatAsync("My agent", args);
```

That gives the whole chat screen: prompt, streamed replies, tool badges, `/theme` and the other commands, conversation memory and Ctrl+C. [SimpleAgent/Program.cs](agent-console/SimpleAgent/Program.cs) is an example.

```xml
<ProjectReference Include="..\agent-console\AgentUi\AgentUi.csproj" />
```

## Older agents with the look

Run them as before ([agent-commands.md](agent-commands.md)). On screen, `daily standup` now looks like this:

```text
Standup, Wednesday 30 December
━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━

◆ Yesterday
▸ sample-app: Add integration test for checkout.
▸ sample-app: Add order API.

◆ Blockers
▸ None.

 ✓  Saved C:\Users\User\.daily-assistant\drafts\standup-2026-12-30.md
```

And the question agent:

```text
   ◆ calculator   {"expression":"4823 * 77"}  → 371371
The answer is 371,371.
```

![A chat in the midnight theme](agent-console/preview-chat.png)

The two images here are drawn from the library's real output in a browser. They are not screenshots of your terminal, so fonts will differ a little.

## Run it

Ollama must be running.

```powershell
cd "E:\repos\Local AI Models\agent-console"
dotnet run --project SimpleAgent
```

| Option, after `--` | Does |
| --- | --- |
| `--theme nord` | Uses a theme for this run only |
| `--themes` | Shows every theme and exits |
| `--sample` | Shows every screen element and exits |
| `--model qwen3.5:2b-q4_K_M` | Uses the bigger model |

For example: `dotnet run --project SimpleAgent -- --theme gruvbox`

## Try these, in order

Type each line at the `YOU ❯` prompt:

```text
What is today's date?
What is 4823 multiplied by 77?
How do I add up numbers in C#?
/themes
/theme
/theme everforest
/sample
Tell me a long story about a lighthouse keeper, at least 300 words.     (press Ctrl+C while it writes)
/clear
/help
/exit
```

## Sample output

From a run on this PC, default model. Colours are not shown in this text.

```text
  █▀ █ █▀▄▀█ █▀█ █   █▀▀    ▄▀█ █▀▀ █▀▀ █▄ █ ▀█▀
  ▄█ █ █ ▀ █ █▀▀ █▄▄ ██▄    █▀█ █▄█ ██▄ █ ▀█  █
  ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
   MODEL   qwen3.5:0.8b-q8_0
   TOOLS   get_date_time, calculator
   THEME   midnight
  Type a question, or /help. Ctrl+C stops a reply.

   YOU  ❯ What is today's date?

   ◆ get_date_time   → 2026-12-30 (Wednesday), 14:46

  ✦ Simple Agent
  ▎ Today's date is December 30, 2026.
  ↳ 14.3 s  ·  6 words

   YOU  ❯ What is 4823 multiplied by 77?

   ◆ calculator   4823 * 77  → 371371

  ✦ Simple Agent
  ▎ The result of multiplying 4823 by 77 is 371,371.
  ↳ 4.3 s  ·  9 words
```

Changing theme redraws the title and saves your choice:

```text
   ✓  Theme nord saved in C:\Users\User\.agent-ui\theme.json
```

Ctrl+C stops a reply and keeps the program open:

```text
  ✦ Simple Agent
  ▎ The world outside the glass tower of Lighthouse Keeper's Cove seemed to have shifted its focus
  ▎ from the distant horizon to the quiet
   !  Stopped.
```

## Themes

![Every theme on the background it was designed for](agent-console/preview-themes.png)

| Theme | Feel | Designed for |
| --- | --- | --- |
| `midnight` (default) | Cool blue and violet, after [Tokyo Night](https://github.com/enkia/tokyo-night-vscode-theme) | dark |
| `nord` | Calm arctic blues, low saturation, after [Nord](https://www.nordtheme.com) | dark |
| `mocha` | Soft pastels, after [Catppuccin](https://catppuccin.com/palette) Mocha | dark |
| `rosepine` | Muted rose and iris, after [Rosé Pine](https://rosepinetheme.com) | dark |
| `everforest` | Gentle greens, after [Everforest](https://github.com/sainnhe/everforest) | dark |
| `gruvbox` | Warm, low glare, after [Gruvbox](https://github.com/morhetz/gruvbox) | dark |
| `solarized` | Teal and blue, after [Solarized](https://ethanschoonover.com/solarized) Dark | dark |
| `latte` | Soft light, after [Catppuccin](https://catppuccin.com/palette) Latte | light |
| `solarized-light` | Warm paper, after [Solarized](https://ethanschoonover.com/solarized) Light | light |
| `light` | Crisp colours on white | light |
| `aurora`, `ember`, `neon`, `gold` | Vivid; `neon` is the most saturated | dark |
| `contrast` | High contrast for bright rooms or tired eyes | dark |
| `plain` | No colour | any |

For long sessions on a dark terminal, start with `everforest`, `nord` or `gruvbox`. On a light terminal, use `light`, `latte` or `solarized-light`: type `/theme light` in the chat agent, and every agent uses it.

Your VS Code terminal was dark when this was built, so the light themes need the background setting below.

**What "easy on the eyes" was checked against:** every text colour has a contrast of at least 5.1:1 against the theme's own background, above the [4.5:1 accessibility guideline](https://www.w3.org/WAI/WCAG21/Understanding/contrast-minimum.html). Dark themes were also checked on the usual near-black terminal backgrounds, light themes on white. Comfort is personal and was not tested.

The palettes are based on the projects linked above, with some colours lightened or darkened to pass that check. They were not compared with the projects' current files.

### Set the matching background

A program does not change your terminal's background. For the exact look, or to use a light theme, set the colour shown by `/themes`:

- **VS Code** (settings.json): `"workbench.colorCustomizations": { "terminal.background": "#282828" }`
- For a **light theme** in VS Code, switching VS Code to a light colour theme is simplest. Setting only the background would leave other terminal text too pale.
- **Windows Terminal:** Settings → your profile → Appearance → Color scheme

VS Code may also adjust colours it thinks are hard to read. To see them exactly, set `"terminal.integrated.minimumContrastRatio": 1`.

## Change or add a theme

Your file is `C:\Users\User\.agent-ui\theme.json`. It applies to every agent that uses the library.

```powershell
notepad "$env:USERPROFILE\.agent-ui\theme.json"
```

```jsonc
{
  "preset": "mine",
  "themes": {
    // a new theme, starting from a built-in one
    "mine": { "base": "nord", "about": "My colours", "accent": "#88C0D0", "gradient": ["#8FBCBB", "#B48EAD"] },
    // a change to a built-in theme
    "gruvbox": { "text": "#FBF1C7" }
  },
  "colors": {},          // applied on top of whichever theme is in use
  "gradient": [],        // same, for the title
  "symbols": "unicode",  // or "ascii" if you see empty boxes
  "banner": true,        // big block-letter title
  "answerBar": true,     // bar beside replies; turn off if you copy replies often
  "markdown": true,      // show bold, code, lists and code blocks
  "spinner": true,
  "showToolCalls": true,
  "showTiming": true
}
```

Type `/reload` after saving. Your file from the first version still works; delete it to have it recreated with these examples in it.

| Colour name | Used for |
| --- | --- |
| `accent` | Tool badges, headings, borders, menu selection |
| `prompt` | `YOU` badge, bullets, bold words |
| `reply` | What the agent says. Green in `midnight` and `light`; other themes use `text` |
| `text` | Other writing: header details, section titles, table cells |
| `muted` | Timing, hints, tool results |
| `code` | Code and tool inputs |
| `success`, `warning`, `error` | The three message types |
| `onAccent` | Writing on a coloured badge |
| `gradient` | Title, rules, speaker name, reply bar (a list of colours) |

To pick your own reply colour for every theme, set `"colors": { "reply": "#9ECE6A" }`. In the older agents, which print plain lines, the reply colour applies to all ordinary output.

To change the built-in set for good, edit [AgentUi/themes.json](agent-console/AgentUi/themes.json). It is built into the library, so rebuild afterwards.

The font and its size are set in your terminal, not by a program. Piped output and the `NO_COLOR` variable give plain text.

## How it is built

| File | What it holds |
| --- | --- |
| [UseAgentUi.props](agent-console/UseAgentUi.props) and [AutoStyle.cs](agent-console/AutoStyle.cs) | The one-line import for console programs |
| [AgentUi/ConsoleStyle.cs](agent-console/AgentUi/ConsoleStyle.cs) | Colours ordinary console output, line by line |
| [AgentUi/AgentChat.cs](agent-console/AgentUi/AgentChat.cs) | `agent.ChatAsync` |
| [AgentUi/ChatScreen.cs](agent-console/AgentUi/ChatScreen.cs) | Prompt, slash commands, Ctrl+C |
| [AgentUi/AgentConsole.cs](agent-console/AgentUi/AgentConsole.cs) | Screen elements, if you want to draw your own |
| [AgentUi/ReplyWriter.cs](agent-console/AgentUi/ReplyWriter.cs) | Streams a reply: wrapping, side bar, Markdown |
| [AgentUi/themes.json](agent-console/AgentUi/themes.json), [ThemeStore.cs](agent-console/AgentUi/ThemeStore.cs), [Theme.cs](agent-console/AgentUi/Theme.cs) | The themes and how they load |
| [AgentUi/BlockFont.cs](agent-console/AgentUi/BlockFont.cs) | The block letters for titles |

It uses [Spectre.Console](https://spectreconsole.net) 0.58.0.

## Things to know

- With the one-line import, a `**bold**` word that the model streams a few characters at a time keeps its stars. The chat screen renders it.
- In one test run PowerShell reported "The handle is invalid" in a hidden test window after a styled command. It did not come back in later runs, and the cause is unknown. If you see it, delete the import line to rule the library out.

- A bold or code mark is removed only when its closing partner arrives, so text such as `2**10` stays as written. Piped output keeps the reply exactly as the model wrote it.
- The default model sometimes mixes up "you" and "I". `qwen3.5:2b-q4_K_M` did better in testing.
- On the default model a disk-space tool failed every time (a broken tool call, Ollama error 500), and adding "no Markdown" to the instructions stopped it calling the date tool (0 of 5). Small samples of 4 or 5 tries.
- The chat remembers until `/clear` or exit. The model reads at most 4,096 tokens, so a long chat loses its oldest part.
