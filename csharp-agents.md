# C# agents

Checked on this PC: 2026-12-30. The code is in [agents/](agents/).

A small agent that answers one question at a time using four tools: a calculator, today's date, and listing and reading files in one folder.

**Contents:** [Run it, step by step](#run-it-step-by-step) · [Where your input is saved](#where-your-input-is-saved) · [Options](#options) · [The three modes](#the-three-modes) · [Compare models](#compare-models) · [Change it](#change-it) · [If something goes wrong](#if-something-goes-wrong)

All sample output below was captured on this PC with made-up files. Folder paths are written as your temp folder. Your wording and timings may differ.

## Run it, step by step

Use PowerShell.

### 1. Check what you need

```powershell
dotnet --version     # 10.0 or newer; this PC has 11.0.101
ollama --version     # this PC has 0.40.26
```

If either is missing, install the [.NET SDK](https://dotnet.microsoft.com/download) or [Ollama](https://ollama.com/download), then open a new terminal.

### 2. Download the models

```powershell
ollama pull qwen3.5:0.8b-q8_0      # the default, about 1.0 GB
ollama pull qwen3.5:2b-q4_K_M      # optional, about 1.9 GB
ollama list                        # check they are there
```

### 3. Build

```powershell
cd "E:\repos\Local AI Models\agents"
dotnet build
```

The first build downloads packages, so it needs the internet. It ends like this:

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

### 4. Make a practice folder

The agent can read files in one folder. Create some to ask about:

```powershell
$demo = "$env:TEMP\agent-demo"
New-Item -ItemType Directory -Force $demo | Out-Null
Set-Content "$demo\shopping.txt" "Shopping list", "- milk: 2 litres", "- eggs: 18"
Set-Content "$demo\meeting.txt" "Project sync moved to Thursday at 15:45 in room 3B."
Set-Content "$demo\budget.csv" "item,amount", "rent,950", "food,340", "transport,85"
```

### 5. Ask questions

Run these from the `agents` folder. Lines starting `->` show each tool the agent used and what came back; the last lines are the answer.

**A calculation:**

```powershell
dotnet run -- "What is 4823 multiplied by 77?"
```

```text
  -> calculator({"expression":"4823 * 77"}) = 371371
The answer is 371,371.
```

**A question about a file.** Here the model guessed a wrong file name, read the error and corrected itself:

```powershell
dotnet run -- --folder $demo "One of my files is a shopping list. How many eggs do I need?"
```

```text
  -> read_file({"name":"shopping_list.txt"}) = Error: no file called shopping_list.txt. Files here: | budget.csv | meeting.txt | shop...
  -> read_file({"name":"shopping.txt"}) = Shopping list | - milk: 2 litres | - eggs: 18 |
You need 18 eggs for your shopping list.
```

**The same job through Microsoft Agent Framework, using two tools:**

```powershell
dotnet run -- --folder $demo --mode framework "Add up all the amounts in budget.csv."
```

```text
  -> read_file(name=budget.csv) = item,amount | rent,950 | food,340 | transport,85 |
  -> calculator(expression=950 + 340 + 85) = 1375
The total amount in budget.csv is 1,375.
```

**Another model:**

```powershell
dotnet run -- --folder $demo --mode framework --model qwen3.5:2b-q4_K_M "According to meeting.txt, what time is the meeting?"
```

```text
  -> read_file(name=meeting.txt) = Project sync moved to Thursday at 15:45 in room 3B. |
According to the meeting.txt file, the project sync is scheduled for **Thursday at 15:45** in room 3B.
```

**A file that does not exist:**

```powershell
dotnet run -- --folder $demo "What does the file diary.txt say?"
```

```text
  -> read_file({"name":"diary.txt"}) = Error: no file called diary.txt. Files here: | budget.csv | meeting.txt | shopping.txt
I was unable to find a file named "diary.txt" in your folder. The files available are: budget.csv, meeting.txt, and shopping.txt. Could you please check if the correct filename is used?
```

**`json` mode, which works for a calculation but not for this file question:**

```powershell
dotnet run -- --folder $demo --mode json "What is 4823 multiplied by 77?"
dotnet run -- --folder $demo --mode json "According to meeting.txt, what time is the meeting?"
```

```text
  -> calculator((4823 * 77)) = 371371
371371
```

```text
  -> get_current_date() = 2026-12-30 (Wednesday), 12:44
The meeting is scheduled for 12:44.
```

The second answer is **wrong**: it never read the file and reported the current time instead.

## Where your input is saved

| What | Saved? |
| --- | --- |
| Your question | Not by the agent. PowerShell keeps the commands you type in its history file: `(Get-PSReadLineOption).HistorySavePath` |
| The answer | No. It is only printed |
| The conversation | No. Every run starts fresh |
| Files in `--folder` | They stay where they are and are only read |
| Benchmark results | Only if you add `--out <file>` |

Without `--folder`, the agent reads the folder you run it from.

To keep the output, tool lines and answer, send it to a file:

```powershell
dotnet run -- --folder $demo "Which files are in my folder?" > "$demo\answer.txt"
```

## Options

```powershell
dotnet run -- --help
```

```text
Ask:    dotnet run -- [--mode tools|json|framework] [--model NAME] [--folder PATH] [--think] "question"
Score:  dotnet run -- test MODEL [MODEL...] [--mode NAME]... [--trials N] [--think] [--out FILE]
```

| Option | Effect | Default |
| --- | --- | --- |
| `--mode tools`, `json` or `framework` | How the agent loop works (below) | `tools` |
| `--model <name>` | Which Ollama model to use | `qwen3.5:0.8b-q8_0` |
| `--folder <path>` | The folder the agent may read | current folder |
| `--think` | Let the model think first; slower | off |

## The three modes

| Mode | How it works | Code |
| --- | --- | --- |
| `tools` | Hand-written loop using Ollama's [tool calling](https://docs.ollama.com/capabilities/tool-calling). Also handles a tool call the model types as plain text | `HandWrittenAgent.cs` |
| `json` | Hand-written loop where each reply must match a [JSON schema](https://docs.ollama.com/capabilities/structured-outputs) | `HandWrittenAgent.cs` |
| `framework` | [Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/overview/) runs the loop; [OllamaSharp](https://github.com/awaescher/OllamaSharp) connects it to Ollama | `FrameworkAgent.cs` |

Start from `framework` to build something bigger in the usual .NET way. Read `HandWrittenAgent.cs` to see what an agent loop does.

Packages: [`Microsoft.Agents.AI` 1.29.0](https://www.nuget.org/packages/Microsoft.Agents.AI/1.29.0) and [`OllamaSharp` 5.5.7](https://www.nuget.org/packages/OllamaSharp/5.5.7), the latest stable versions on 2026-12-30.

## Compare models

This runs eight small tasks. A task passes only if the answer is right and the needed tool was used.

```powershell
dotnet run -- test qwen3.5:0.8b-q8_0 --trials 1 --out "$demo\runs.jsonl"
```

```text
qwen3.5:0.8b-q8_0 [tools] passed 8/8 | median 7.0s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=1 find=1 sum=1 missing=1
qwen3.5:0.8b-q8_0 [json] passed 4/8 | median 3.1s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=0 find=0 sum=0 missing=0
qwen3.5:0.8b-q8_0 [framework] passed 8/8 | median 6.0s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=1 find=1 sum=1 missing=1
```

`runs.jsonl` gets one line per run:

```text
{"model":"qwen3.5:0.8b-q8_0","mode":"tools","think":false,"task":"math","seed":1,"passed":true,"tools":["calculator"],"seconds":6.7,"answer":"The answer is 371,371."}
```

Add `--mode tools` to test one mode, or name several models. `--trials` defaults to 3.

### Measured on this PC

2026-12-30, `qwen3.5:0.8b-q8_0`, eight tasks, three tries each:

| Mode | Passed | Median time per task | Memory loaded |
| --- | --- | --- | --- |
| `tools` | 24 of 24 | 3.4 s | 1.1 GB |
| `framework` | 24 of 24 | 3.5 s | 1.1 GB |
| `json` | 12 of 24 | 2.2 s | 1.1 GB |

With this model, use `tools` or `framework`. `json` failed every task that needed a file read or a "not found" answer. Times depend on what else the PC is doing: a later run of the same tasks had medians about twice as long.

The other models were run once per task, so treat these as rough:

| Model | `tools` | `framework` | `json` | Memory loaded |
| --- | --- | --- | --- | --- |
| `qwen3.5:2b-q4_K_M` | 8 of 8, 9.6 s | 7 of 8, 8.3 s | 7 of 8, 5.9 s | 1.6 GB |
| `qwen3:1.7b` | 4 of 8, 1.9 s | 4 of 8, 1.9 s | 6 of 8, 3.2 s | 1.9 GB |
| `qwen2.5-coder:1.5b` | 0 of 8, 2.0 s | 0 of 8, 1.2 s | 5 of 8, 2.7 s | 1.2 GB |

Times are the median per task.

Don't use `qwen2.5-coder:1.5b` with `tools` or `framework`: in the failed answers checked, it wrote tool calls as text or called the wrong tool, and Ollama rejected 4 of its replies in `tools` mode as malformed.

## Change it

**Add a tool:** in `agents/Tools.cs`, write a method with `[Description]` on it and on each parameter, then add one line to `All()`. All three modes pick it up. `json` mode passes a single text value, so keep tools to one text parameter if you use that mode.

**What the tools can do:**

- They only read. They cannot write or delete.
- `read_file` opens only files directly inside `--folder`: no subfolders, and no links.
- A file is cut off after 4,000 characters.
- The agent stops after 6 steps.

## If something goes wrong

| You see | Do this |
| --- | --- |
| `Cannot reach Ollama. Start the Ollama app and try again.` | Start Ollama from the Start menu |
| `model '...' not found`, or `is the model '...' downloaded?` | Check the name with `ollama list`, then `ollama pull <model>` |
| `no such folder: ...` | Check the `--folder` path |
| `unknown option` or `unknown mode` | Run `dotnet run -- --help` |
| `dotnet` is not recognized | Install the .NET SDK and open a new terminal |
| The first answer is slow | The model is loading; it stays loaded for a few minutes |
