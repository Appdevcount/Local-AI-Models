# Agent commands: run them in order

Run on this PC on 2026-12-30. Copy each block into a PowerShell terminal (VS Code's is fine), top to bottom.

- The sample output is from real runs on this PC. Folder paths are shown as you will see them.
- The model's wording and the times differ from run to run. The radar shows different news each day.
- Steps 1 to 5 use **practice data** in a temporary folder. Your real notes are not touched until step 6.
- In a terminal, both agents now show the [shared console look](console-ui.md): headings as `◆`, bullets as `▸`, tool lines as badges, in colour. The sample output below shows the plain text, which is what you get when piped and what drafts contain.

| Agent | What it does | Steps |
| --- | --- | --- |
| Question agent ([agents/](agents/)) | Answers questions using a calculator, the date and files in one folder | 1, 2 |
| Daily assistant ([daily-assistant/](daily-assistant/)) | Day log, standup, weekly update, tech news | 3, 4, 5 |

## 0. Set up (run again in every new terminal)

### Check the tools

```powershell
dotnet --version
ollama list
```

```text
11.0.101
NAME                  ID              SIZE      MODIFIED
qwen3.5:2b-q4_K_M     1e2d21a4f03a    1.9 GB    2 hours ago
qwen3:1.7b            8f68893c685c    1.4 GB    2 hours ago
qwen3.5:0.8b-q8_0     7c00f78aed0f    1.0 GB    2 hours ago
qwen2.5-coder:1.5b    d7372fd82851    986 MB    16 hours ago
```

Only if a `qwen3.5` model is missing:

```powershell
ollama pull qwen3.5:0.8b-q8_0
ollama pull qwen3.5:2b-q4_K_M
```

### Create the practice files

This makes three sample files, a sample git repository with 6 commits dated yesterday, and a `daily` command.

```powershell
$repo = "E:\repos\Local AI Models"
$demo = "$env:TEMP\agent-demo"
$yesterday = (Get-Date).AddDays(-1).ToString("yyyy-MM-dd")
$lastWeek = (Get-Date).AddDays(-7).ToString("yyyy-MM-dd")

New-Item -ItemType Directory -Force "$demo\files" | Out-Null
Set-Content "$demo\files\shopping.txt" "Shopping list", "- milk: 2 litres", "- eggs: 18", "- bread: 1 loaf"
Set-Content "$demo\files\meeting.txt" "Project sync moved to Thursday at 15:45 in room 3B."
Set-Content "$demo\files\budget.csv" "item,amount", "rent,950", "food,340", "transport,85"

if (-not (Test-Path "$demo\sample-app\.git")) {
    git init --quiet "$demo\sample-app"
    git -C "$demo\sample-app" config user.email "sample@example.com"
    git -C "$demo\sample-app" config user.name "Sample User"
    $env:GIT_AUTHOR_DATE = "$yesterday 10:00:00"
    $env:GIT_COMMITTER_DATE = "$yesterday 10:00:00"
    foreach ($message in "add order API", "add retry policy to billing client", "fix null check in order mapper",
            "add health endpoint", "update NuGet packages", "add integration test for checkout") {
        git -C "$demo\sample-app" commit --quiet --allow-empty -m $message
    }
    Remove-Item Env:GIT_AUTHOR_DATE, Env:GIT_COMMITTER_DATE
}

$env:DAILY_HOME = "$demo\daily-home"
function daily { & "$repo\daily-assistant\daily.cmd" @args }
New-Item -ItemType Directory -Force $env:DAILY_HOME | Out-Null
if (-not (Test-Path "$env:DAILY_HOME\config.json")) {
    @{ engagement = "Contoso order platform"; repos = @("$demo\sample-app".Replace('\', '/')) } |
        ConvertTo-Json | Set-Content "$env:DAILY_HOME\config.json" -Encoding utf8
}
```

No output means it worked.

---

## 1. Question agent

```powershell
cd "$repo\agents"
dotnet run -- --help
```

```text
Ask:    dotnet run -- [--mode tools|json|framework] [--model NAME] [--folder PATH] [--think] "question"
Score:  dotnet run -- test MODEL [MODEL...] [--mode NAME]... [--trials N] [--think] [--out FILE]
```

A line starting `->` shows the agent using a tool. The last lines are its answer.

### Calculator, date, general knowledge

```powershell
dotnet run -- "What is 4823 multiplied by 77?"
```

```text
  -> calculator({"expression":"4823 * 77"}) = 371371
The answer is 371,371.
```

```powershell
dotnet run -- "What is today's date?"
```

```text
  -> get_current_date({}) = 2026-12-30 (Wednesday), 13:04
Today's date is December 30, 2026 at 13:04.
```

```powershell
dotnet run -- "What is the capital of France?"
```

```text
The capital of France is Paris.
```

### Questions about your files

`--folder` is the only folder the agent can read. It cannot change or delete anything.

```powershell
dotnet run -- --folder "$demo\files" "Which files are in my folder?"
```

```text
  -> list_files({}) = budget.csv | meeting.txt | shopping.txt
I can see you have the following files in your folder:

1. budget.csv
2. meeting.txt
3. shopping.txt
```

```powershell
dotnet run -- --folder "$demo\files" "According to meeting.txt, what time is the meeting?"
```

```text
  -> read_file({"name":"meeting.txt"}) = Project sync moved to Thursday at 15:45 in room 3B. |
The meeting is scheduled for 15:45 (3:45 PM) on Thursday.
```

```powershell
dotnet run -- --folder "$demo\files" "One of my files is a shopping list. How many eggs do I need?"
```

It guessed a wrong file name first, then corrected itself:

```text
  -> read_file({"name":"shopping_list.txt"}) = Error: no file called shopping_list.txt. Files here: | budget.csv | meeting.txt | shop...
  -> read_file({"name":"shopping.txt"}) = Shopping list | - milk: 2 litres | - eggs: 18 | - bread: 1 loaf |
You need **18 eggs** for your shopping list.
```

```powershell
dotnet run -- --folder "$demo\files" "Add up all the amounts in budget.csv."
```

`\u002B` is just how `+` is printed.

```text
  -> read_file({"name":"budget.csv"}) = item,amount | rent,950 | food,340 | transport,85 |
  -> calculator({"expression":"950 \u002B 340 \u002B 85"}) = 1375
The total amount in budget.csv is 1,375.
```

```powershell
dotnet run -- --folder "$demo\files" "What does the file diary.txt say?"
```

```text
  -> read_file({"name":"diary.txt"}) = Error: no file called diary.txt. Files here: | budget.csv | meeting.txt | shopping.txt
I was unable to find a file named "diary.txt" in your folder. The files available are: budget.csv, meeting.txt, and shopping.txt. Could you please check if the correct filename is used?
```

To ask about your own files, point `--folder` at any folder. It reads files directly in that folder, not in subfolders.

### Other ways to run it

Microsoft Agent Framework runs the loop:

```powershell
dotnet run -- --mode framework --folder "$demo\files" "According to meeting.txt, what time is the meeting?"
```

```text
  -> read_file(name=meeting.txt) = Project sync moved to Thursday at 15:45 in room 3B. |
According to the meeting.txt file, the meeting is scheduled for Thursday at 15:45.
```

JSON mode. With the default model it often fails on file questions, so prefer `tools` (the default) or `framework`:

```powershell
dotnet run -- --mode json "What is 4823 multiplied by 77?"
```

```text
  -> calculator((4823 * 77)) = 371371
371371
```

A bigger model (this run took 31 s; the runs above took 5 to 14 s):

```powershell
dotnet run -- --model qwen3.5:2b-q4_K_M --folder "$demo\files" "Add up all the amounts in budget.csv."
```

```text
  -> read_file({"name":"budget.csv"}) = item,amount | rent,950 | food,340 | transport,85 |
  -> calculator({"expression":"950 \u002B 340 \u002B 85"}) = 1375
The total of all amounts in the budget.csv file is **1375**.

Here's the breakdown:
- Rent: 950
- Food: 340
- Transport: 85
```

Let the model think first (slower):

```powershell
dotnet run -- --think "What is 15 percent of 2400?"
```

```text
  -> calculator({"expression":"(15/100) * 2400"}) = 360.00
The answer is **360**.

To break it down:
- 15% means 15/100 or 0.15
- 0.15 × 2400 = 360
```

## 2. Compare models

Eight small tasks, scored pass or fail. All three modes on one model (took under 3 minutes):

```powershell
dotnet run -- test qwen3.5:0.8b-q8_0 --trials 1
```

```text
qwen3.5:0.8b-q8_0 [tools] passed 8/8 | median 7.5s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=1 find=1 sum=1 missing=1
qwen3.5:0.8b-q8_0 [json] passed 4/8 | median 3.6s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=0 find=0 sum=0 missing=0
qwen3.5:0.8b-q8_0 [framework] passed 8/8 | median 7.9s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=1 find=1 sum=1 missing=1
```

These times are about twice those recorded earlier the same day in [csharp-agents.md](csharp-agents.md). The cause was not checked.

Two models, one mode, results saved to a file (took 2 minutes):

```powershell
dotnet run -- test qwen3.5:0.8b-q8_0 qwen3.5:2b-q4_K_M --mode tools --trials 1 --out "$demo\runs.jsonl"
Get-Content "$demo\runs.jsonl" -TotalCount 2
```

```text
qwen3.5:0.8b-q8_0 [tools] passed 8/8 | median 7.3s per task | 1.1 GB loaded
    math=1 date=1 no-tool=1 list=1 read=1 find=1 sum=1 missing=1
qwen3.5:2b-q4_K_M [tools] passed 8/8 | median 8.2s per task | 1.6 GB loaded
    math=1 date=1 no-tool=1 list=1 read=1 find=1 sum=1 missing=1
{"model":"qwen3.5:0.8b-q8_0","mode":"tools","think":false,"task":"math","seed":1,"passed":true,"tools":["calculator"],"seconds":9.2,"answer":"The answer is 371,371."}
{"model":"qwen3.5:0.8b-q8_0","mode":"tools","think":false,"task":"date","seed":1,"passed":true,"tools":["get_current_date"],"seconds":4.9,"answer":"Today\u0027s date is December 30, 2026 at 13:09."}
```

Optional longer comparison (not run for this file; estimated 15 to 20 minutes):

```powershell
dotnet run -- test qwen3:1.7b qwen3.5:2b-q4_K_M --trials 3 --out "$demo\runs-full.jsonl"
```

---

## 3. Day log and standup

```powershell
daily --help
```

```text
daily log "done: ..."         add a note (done, next, plan, decision, win, risk, blocker, ask)
daily log                     show this week's notes
daily standup                 yesterday, today and blockers
daily update                  weekly engagement update  [--last] [--status green|amber|red]
daily radar                   tech news for you         [--days 7] [--top 8] [--all]
daily config                  show where your settings and notes are

standup, update, radar:  [--ai  add the local model's wording]  [--model NAME  (implies --ai)]
log also takes: --date yyyy-MM-dd
```

```powershell
daily config
```

```text
Settings: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\config.json
Notes:    C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\log.txt
Drafts:   C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\drafts
```

### Add notes

The word before the colon is the type. Without one, the note counts as `done`.

```powershell
daily log --date $yesterday "done: reviewed the integration design"
daily log --date $yesterday "decision: use Service Bus between order and billing"
daily log "done: agreed the error handling approach"
daily log "win: build time cut from 14 to 6 minutes"
daily log "next: walk the team through the retry design"
daily log "plan: load test the checkout flow"
daily log "risk: test data is late and may delay testing"
daily log "blocker: waiting for access to the test subscription"
daily log "ask: need a decision on the hosting budget"
```

Each command answers with one line:

```text
Noted (done, 2026-12-29): reviewed the integration design
Noted (decision, 2026-12-29): use Service Bus between order and billing
Noted (done, 2026-12-30): agreed the error handling approach
...
```

```powershell
daily log
```

```text
Tue 29 Dec 13:11  done      reviewed the integration design
Tue 29 Dec 13:11  decision  use Service Bus between order and billing
Wed 30 Dec 13:11  done      agreed the error handling approach
Wed 30 Dec 13:11  win       build time cut from 14 to 6 minutes
Wed 30 Dec 13:11  next      walk the team through the retry design
Wed 30 Dec 13:11  plan      load test the checkout flow
Wed 30 Dec 13:11  risk      test data is late and may delay testing
Wed 30 Dec 13:11  blocker   waiting for access to the test subscription
Wed 30 Dec 13:11  ask       need a decision on the hosting budget

All notes: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\log.txt
```

### Standup

Built from your notes and your git commits.

```powershell
daily standup
```

```text
# Standup, Wednesday 30 December

## Yesterday
- Reviewed the integration design.
- Use Service Bus between order and billing.
- sample-app: Add integration test for checkout.
- sample-app: Update NuGet packages.
- sample-app: Add health endpoint.
- sample-app: Fix null check in order mapper.
- sample-app: Add retry policy to billing client.
- sample-app: Add order API.

## Today
- Agreed the error handling approach.
- Build time cut from 14 to 6 minutes.
- Plan: Walk the team through the retry design.

## Blockers
- Waiting for access to the test subscription.

Saved: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\drafts\standup-2026-12-30.md
```

With `--ai`, the model shortens a list of more than 4 commits (12 s):

```powershell
daily standup --ai
```

```text
...
## Yesterday
- Reviewed the integration design.
- Use Service Bus between order and billing.
sample-app, condensed by the model from 6 commits:
- Added integration tests for checkout functionality.
- Updated NuGet packages and implemented a new health endpoint.
- Fixed a null check issue in the order mapper and added retry policies to the billing client.
- Implemented the new order API.
...
```

`--model` picks another model and turns `--ai` on:

```powershell
daily standup --model qwen3.5:0.8b-q8_0
```

```text
...
sample-app, condensed by the model from 6 commits:
- Add integration tests for checkout functionality.
- Update NuGet packages and add new order API endpoints.
- Implement health endpoint and fix null checks in the order mapper.
...
```

## 4. Weekly engagement update

If today is a Monday, the two "yesterday" notes belong to last week and will not appear in this week's update.

```powershell
daily update --status amber
```

```text
# Weekly engagement update: Contoso order platform
Week of 28 December 2026

**Overall status: Amber**

## Decisions and benefits
- Use Service Bus between order and billing.
- Build time cut from 14 to 6 minutes.

## Risks and issues
- Test data is late and may delay testing.
- Waiting for access to the test subscription.

## Support needed
- Need a decision on the hosting budget.

## Progress this week
- Reviewed the integration design.
- Agreed the error handling approach.

## Plan for next week
- Load test the checkout flow.


Saved: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\drafts\leadership-2026-12-28.md
```

### Last week

```powershell
daily log --date $lastWeek "done: kicked off the integration design"
daily update --last --status green
```

```text
Noted (done, 2026-12-23): kicked off the integration design
# Weekly engagement update: Contoso order platform
Week of 21 December 2026

**Overall status: Green**

## Progress this week
- Kicked off the integration design.

Nothing logged for: Decisions and benefits (decision:), Risks and issues (risk:), Support needed (ask:), Plan for next week (plan:)

Saved: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\drafts\leadership-2026-12-21.md
```

### With a model-written summary

```powershell
daily update --status amber --ai
```

It prints the update, then a draft summary and a question. Press Enter to leave the summary out, type `y` to include it, or type what to change. In this sample, `make it shorter` and then `y` were entered:

```text
...
Model's draft summary (check every claim, especially causes and numbers):

Service Bus is being implemented between order and billing to reduce build time from 14 to 6 minutes, while testing data delays are expected due to late delivery and subscription access issues. The team has agreed on an error handling approach and requires a decision regarding the hosting budget before proceeding. Next week will focus on load testing the checkout flow.

Add it to the update? y = yes, Enter = no, or say what to change: make it shorter
Service Bus reduces build time from 14 to 6 minutes, though testing delays are expected due to late delivery and subscription access issues. The team has agreed on an error handling approach and requires a decision on hosting budget before proceeding. Next week focuses on load testing the checkout flow.

Add it to the update? y = yes, Enter = no, or say what to change: y

Saved: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\drafts\leadership-2026-12-28.md
```

**Check before you type `y`.** The summary above is wrong: no note says Service Bus reduced the build time.

### Open the saved drafts

```powershell
Get-ChildItem "$env:DAILY_HOME\drafts"
notepad (Get-ChildItem "$env:DAILY_HOME\drafts\leadership-*.md" | Sort-Object Name | Select-Object -Last 1).FullName
```

Files: `leadership-<monday>.md`, `standup-<date>.md`, `radar-<date>.md`. When a draft changes, the earlier one is kept as `.previous.md`.

## 5. Tech radar

Needs internet. It downloads public news feeds and sends none of your notes.

```powershell
daily radar --top 3
```

```text
Reading 7 feeds...

## [In preview] Public Preview: One click upgrade to Hyperscale
Azure service updates, 28 Dec
https://azure.microsoft.com/updates?id=583246
The new upgrade to Azure SQL Database Hyperscale experience in SQL Server Management Studio (SSMS) provides an integrated, end-to-end path to modernize SQL Server databases to Azure.

## Automations cron trigger and more in Copilot for JetBrains
GitHub Changelog, 24 Dec
https://blog.github.com/changelog/2026-12-24-automations-cron-trigger-and-more-in-copilot-for-jetbrains/
This update brings inline chat handoff, more scheduling options for automations, and new ways to start remote sessions in GitHub Copilot for JetBrains.

Saved: C:\Users\User\AppData\Local\Temp\agent-demo\daily-home\drafts\radar-2026-12-30.md
```

(Your run can show up to 3 items.) Run it again and items already shown are skipped:

```powershell
daily radar --top 3
```

```text
Reading 7 feeds...
Nothing new in the last 7 days. Try --days 30, or --all to include items already shown.
```

If there is other unseen news, you will get that in place of this message.

Look further back, including items already shown:

```powershell
daily radar --days 30 --top 2 --all
```

```text
Reading 7 feeds...

## Build a .NET decision agent with Microsoft Agent Framework and Foundry
.NET Blog, 1 Dec
https://devblogs.microsoft.com/dotnet/build-a-decisionpowered-dotnet-agent-with-microsoft-agent-framework-and-microsoft-foundry/
Build a .NET agent that uses Microsoft-Decision-1.1 to classify support tickets, return typed results, and run in Microsoft Foundry Hosted Agents without a conversational model.
...
```

Add the model's opinion under each item (11 s for two):

```powershell
daily radar --all --top 2 --ai
```

```text
...
## [In preview] Public Preview: One click upgrade to Hyperscale
...
Model's take: The new feature allows users to directly upgrade their SQL Server databases to Azure via a single click within SSMS, which matters because it streamlines the migration process and provides immediate visibility into database readiness.
...
```

The take can be wrong. Open the link before relying on it.

---

## 6. Use it for real

### Make `daily` work in every terminal (once)

```powershell
if (-not (Test-Path $PROFILE)) { New-Item -ItemType File -Path $PROFILE -Force | Out-Null }
Add-Content $PROFILE 'function daily { & "E:\repos\Local AI Models\daily-assistant\daily.cmd" @args }'
```

### Leave practice mode and set your details

Open a **new terminal** (this leaves practice mode), then:

```powershell
daily config
notepad "$env:USERPROFILE\.daily-assistant\config.json"
```

`daily config` creates the settings file. Change these two lines, keep the rest:

```json
  "engagement": "Your project name",
  "repos": ["E:/repos/YourApp", "E:/repos/AnotherApp"],
```

Use `/` in paths. `keywords` controls which news the radar keeps, and `feeds` where it looks.

Before putting client information in it, check your employer's and client's rules on AI tools.

### Your daily routine

Type these one at a time, with your own text in place of `...`. These write to your real notes.

```text
daily standup                      # morning
daily log "done: ..."              # as things happen
daily log "risk: ..."
daily radar                        # when you want news
daily update --status green        # end of week
```

## 7. Clean up the practice data

```powershell
Remove-Item Env:DAILY_HOME -ErrorAction SilentlyContinue
Remove-Item -Recurse -Force "$env:TEMP\agent-demo"
```

---

## Chat agent with the new console look

A third agent, with its own commands and sample output in [console-ui.md](console-ui.md).

```powershell
cd "E:\repos\Local AI Models\agent-console"
dotnet run --project SimpleAgent
```

---

## If something goes wrong

| You see | Do this |
| --- | --- |
| `daily : The term 'daily' is not recognized` | Run step 0 again, or the profile command in step 6 |
| `Cannot reach Ollama. ...` | Start the Ollama app |
| `Ollama error: {"error":"model 'nosuchmodel' not found"}` | Check the name with `ollama list` |
| `Ollama does not have that model. ...` | Same, for `daily` |
| `unknown option --modle` | Check the spelling |
| `the note is empty` | Put text after the colon |
| `--status must be green, amber or red` | Use one of those three |
| `No notes for the week of ...` | Add a note with `daily log` first |
| `Skipped feed ...` | That news site did not answer; the others still show |

The messages for "not recognized", "Cannot reach Ollama" and "Skipped feed" were not triggered in these runs.

## All commands on one page

| Command | Does |
| --- | --- |
| `dotnet run -- "question"` | Ask a question (from the `agents` folder) |
| `dotnet run -- --folder PATH "question"` | Ask about files in a folder |
| `dotnet run -- --mode tools\|json\|framework "question"` | Pick how the agent loop runs |
| `dotnet run -- --model NAME "question"` | Pick the model |
| `dotnet run -- --think "question"` | Think first |
| `dotnet run -- test MODEL... [--mode NAME] [--trials N] [--out FILE]` | Score models |
| `daily log "type: text"` | Add a note; `--date yyyy-MM-dd` for an earlier day |
| `daily log` | This week's notes |
| `daily standup [--ai]` | Standup |
| `daily update [--status green\|amber\|red] [--last] [--ai]` | Weekly update |
| `daily radar [--days N] [--top N] [--all] [--ai]` | Tech news |
| `daily config` | Where settings, notes and drafts are |

`--model NAME` works with `standup`, `update` and `radar`, and turns `--ai` on.

More detail, if you want it later: [csharp-agents.md](csharp-agents.md) and [daily-assistant.md](daily-assistant.md).
