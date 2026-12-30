# Daily assistant

Checked on this PC: 2026-12-30. The code is in [daily-assistant/](daily-assistant/).

Three jobs: a tech radar, a day log with standup, and a weekly engagement update. It is written in C#. By default it uses no AI: everything shown is your notes, your commit messages or the publisher's own words. `--ai` adds wording from a local model through [Microsoft Agent Framework](https://learn.microsoft.com/agent-framework/overview/).

**Contents:** [Set up](#set-up) · [Practice run](#practice-run) · [Use it for real](#use-it-for-real) · [Where your input is saved](#where-your-input-is-saved) · [Note types](#note-types) · [The AI option](#the-ai-option) · [If something goes wrong](#if-something-goes-wrong)

All sample output below was captured on this PC with made-up notes. Folder paths are written as your temp folder. Your dates, news items and AI wording will differ.

## Set up

Use PowerShell.

### 1. Check what you need

```powershell
dotnet --version     # 10.0 or newer; this PC has 11.0.101
git --version        # for commits in the standup
ollama list          # only for --ai
```

For `--ai`, download the model once (about 1.9 GB):

```powershell
ollama pull qwen3.5:2b-q4_K_M
```

### 2. Build

```powershell
cd "E:\repos\Local AI Models\daily-assistant"
dotnet build
```

The first build downloads packages, so it needs the internet. It ends like this:

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

## Practice run

This uses a throwaway folder, so your real notes stay clean. Run the steps in one PowerShell window, from the `daily-assistant` folder.

### 1. Point it at a practice folder

```powershell
$env:DAILY_HOME = "$env:TEMP\daily-demo"
.\daily.cmd config
```

```text
Settings: C:\Users\User\AppData\Local\Temp\daily-demo\config.json
Notes:    C:\Users\User\AppData\Local\Temp\daily-demo\log.txt
Drafts:   C:\Users\User\AppData\Local\Temp\daily-demo\drafts
```

### 2. Make a practice repository

```powershell
$repo = "$env:DAILY_HOME\OrderService"
git init -q $repo
git -C $repo config user.email you@example.com
git -C $repo config user.name You
foreach ($message in "Add retry policy to order submission", "Add unit tests for retry policy", "Add health check endpoint", "Move connection string to Key Vault", "Fix null reference in invoice mapping") {
    git -C $repo commit -q --allow-empty -m $message
}
```

### 3. Change the settings

```powershell
$settings = "$env:DAILY_HOME\config.json"
$json = Get-Content $settings -Raw | ConvertFrom-Json
$json.engagement = "Sample engagement"
$json.repos = @("$repo" -replace '\\', '/')
$json | ConvertTo-Json | Set-Content $settings -Encoding utf8
Get-Content $settings
```

```text
{
    "model":  "qwen3.5:2b-q4_K_M",
    "engagement":  "Sample engagement",
    "repos":  [
                  "C:/Users/User/AppData/Local/Temp/daily-demo/OrderService"
              ],
    "keywords":  [
                     ".NET",
                     "C#",
                     "ASP.NET",
                     "Azure",
                     "agent",
                     "agents",
                     "AI",
                     "Foundry",
                     "MCP",
                     "OpenAI",
                     "Bicep",
                     "AKS",
                     "Functions",
                     "Service Bus",
                     "API Management",
                     "security",
                     "architecture"
                 ],
    "feeds":  [
                  "https://devblogs.microsoft.com/dotnet/feed/",
                  "https://devblogs.microsoft.com/agent-framework/feed/",
                  "https://devblogs.microsoft.com/foundry/feed/",
                  "https://devblogs.microsoft.com/azure-sdk/feed/",
                  "https://www.microsoft.com/releasecommunications/api/v2/azure/rss",
                  "https://azure.microsoft.com/en-us/blog/feed/",
                  "https://github.blog/changelog/feed/"
              ]
}
```

### 4. Add notes

```powershell
$yesterday = (Get-Date).AddDays(-1).ToString('yyyy-MM-dd')
.\daily.cmd log --date $yesterday "done: ran the integration design review with the client architecture team"
.\daily.cmd log --date $yesterday "decision: use Service Bus between order and billing"
.\daily.cmd log --date $yesterday "win: deployment time dropped from 45 to 12 minutes"
.\daily.cmd log --date $yesterday "next: walk the team through the retry design"
.\daily.cmd log "done: reviewed 4 pull requests"
.\daily.cmd log "risk: test data is 1 week late and may delay system testing"
.\daily.cmd log "blocker: waiting for access to the test subscription"
.\daily.cmd log "ask: need approval for one more senior developer from January"
.\daily.cmd log "plan: start system testing"
```

```text
Noted (done, 2026-12-29): ran the integration design review with the client architecture team
Noted (decision, 2026-12-29): use Service Bus between order and billing
Noted (win, 2026-12-29): deployment time dropped from 45 to 12 minutes
Noted (next, 2026-12-29): walk the team through the retry design
Noted (done, 2026-12-30): reviewed 4 pull requests
Noted (risk, 2026-12-30): test data is 1 week late and may delay system testing
Noted (blocker, 2026-12-30): waiting for access to the test subscription
Noted (ask, 2026-12-30): need approval for one more senior developer from January
Noted (plan, 2026-12-30): start system testing
```

If you try this on a Monday, "yesterday" falls in last week, so the weekly update will not include those notes.

List this week's notes:

```powershell
.\daily.cmd log
```

```text
Tue 29 Dec 12:47  done      ran the integration design review with the client architecture team
Tue 29 Dec 12:47  decision  use Service Bus between order and billing
Tue 29 Dec 12:47  win       deployment time dropped from 45 to 12 minutes
Tue 29 Dec 12:47  next      walk the team through the retry design
Wed 30 Dec 12:47  done      reviewed 4 pull requests
Wed 30 Dec 12:47  risk      test data is 1 week late and may delay system testing
Wed 30 Dec 12:47  blocker   waiting for access to the test subscription
Wed 30 Dec 12:47  ask       need approval for one more senior developer from January
Wed 30 Dec 12:47  plan      start system testing

All notes: C:\Users\User\AppData\Local\Temp\daily-demo\log.txt
```

### 5. Standup

```powershell
.\daily.cmd standup
```

```text
# Standup, Wednesday 30 December

## Yesterday
- Ran the integration design review with the client architecture team.
- Use Service Bus between order and billing.
- Deployment time dropped from 45 to 12 minutes.

## Today
- Reviewed 4 pull requests.
- OrderService: Fix null reference in invoice mapping.
- OrderService: Move connection string to Key Vault.
- OrderService: Add health check endpoint.
- OrderService: Add unit tests for retry policy.
- OrderService: Add retry policy to order submission.
- Plan: Walk the team through the retry design.

## Blockers
- Waiting for access to the test subscription.

Saved: C:\Users\User\AppData\Local\Temp\daily-demo\drafts\standup-2026-12-30.md
```

Notes appear as you typed them, so write them the way you would say them.

### 6. Weekly update

```powershell
.\daily.cmd update --status amber
```

```text
# Weekly engagement update: Sample engagement
Week of 28 December 2026

**Overall status: Amber**

## Decisions and benefits
- Use Service Bus between order and billing.
- Deployment time dropped from 45 to 12 minutes.

## Risks and issues
- Test data is 1 week late and may delay system testing.
- Waiting for access to the test subscription.

## Support needed
- Need approval for one more senior developer from January.

## Progress this week
- Ran the integration design review with the client architecture team.
- Reviewed 4 pull requests.

## Plan for next week
- Start system testing.

Saved: C:\Users\User\AppData\Local\Temp\daily-demo\drafts\leadership-2026-12-28.md
```

The saved file holds the same text. The date in its name is the Monday of that week.

### 7. Tech radar

```powershell
.\daily.cmd radar --top 3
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

Saved: C:\Users\User\AppData\Local\Temp\daily-demo\drafts\radar-2026-12-30.md
```

`--top` is a maximum. Run it again and these two are left out, because you have seen them.

### 8. The same with AI (optional)

Each sample below contains a mistake, which is why AI is off by default.

**Summary for the weekly update:**

```powershell
.\daily.cmd update --status amber --ai
```

It prints the update as above, then:

```text
Model's draft summary (check every claim, especially causes and numbers):

Service Bus deployment reduced deployment time to 12 minutes, but test data delays and pending access may impact system testing schedules. Approval is required for one additional senior developer starting in January, and the integration design review with the client architecture team was completed. Progress includes reviewing four pull requests, with system testing scheduled to begin next week.

Add it to the update? y = yes, Enter = no, or say what to change:
```

**Wrong:** the notes never said Service Bus reduced deployment time. Press Enter to leave the summary out. Type `y` to include it, or type a change such as `shorter`.

**Standup:**

```powershell
.\daily.cmd standup --ai
```

```text
## Today
- Reviewed 4 pull requests.
OrderService, condensed by the model from 5 commits:
- Fixed null reference in invoice mapping.
- Moved connection string to Azure Key Vault.
- Added a new health check endpoint and retry policy to order submission.
- Plan: Walk the team through the retry design.
```

**Wrong:** the unit tests are missing. (Only the changed part is shown.)

**Radar:**

```powershell
.\daily.cmd radar --top 2 --all --ai
```

```text
## [In preview] Public Preview: One click upgrade to Hyperscale
Azure service updates, 28 Dec
https://azure.microsoft.com/updates?id=583246
The new upgrade to Azure SQL Database Hyperscale experience in SQL Server Management Studio (SSMS) provides an integrated, end-to-end path to modernize SQL Server databases to Azure.
Model's take: The new "One click upgrade" feature allows users to directly assess and prepare their existing SQL Server databases for migration to Azure without manual intervention. This simplifies the transition process by integrating assessment and preparation steps within SSMS, which is critical for architects aiming to reduce deployment time and minimize operational risk during database modernization.
```

**Not supported by the source:** "without manual intervention" and "reduce deployment time". (One of the two items is shown.)

### 9. Finish the practice

```powershell
Remove-Item Env:DAILY_HOME                              # back to your real notes
Remove-Item -Recurse -Force "$env:TEMP\daily-demo"      # delete the practice data
```

## Use it for real

1. To type `daily` from any folder, create a PowerShell profile if you have none, and open it:

   ```powershell
   if (-not (Test-Path $PROFILE)) { New-Item -ItemType File -Path $PROFILE -Force }
   notepad $PROFILE
   ```

   Add this line, save, and open a new terminal:

   ```powershell
   function daily { & "E:\repos\Local AI Models\daily-assistant\daily.cmd" @args }
   ```

2. Run `daily config`, open the settings file it names, and set:

   | Setting | What to put |
   | --- | --- |
   | `engagement` | The name for the heading of the weekly update |
   | `repos` | Git folders whose commits go in your standup, with `/` in paths, such as `"E:/repos/MyApp"` |
   | `keywords` | Topics the radar should keep |
   | `feeds` | Public RSS or Atom addresses |

3. Then, day to day:

   | When | Command |
   | --- | --- |
   | As things happen | `daily log "done: ..."` |
   | Before standup | `daily standup` |
   | Over coffee | `daily radar` |
   | End of week | `daily update --status green` |
   | For last week | `daily update --last` |

   The radar looks back 7 days and shows up to 8 items. Change that with `--days`, `--top` and `--all`.

## Where your input is saved

Everything is in `%USERPROFILE%\.daily-assistant` (on this PC, `C:\Users\User\.daily-assistant`), outside this repository. The folder is created the first time you run a command. Run `daily config` to see it, or set `DAILY_HOME` to use another.

| File | What it holds |
| --- | --- |
| `log.txt` | Every note you add with `daily log` |
| `config.json` | Your settings |
| `drafts\standup-<date>.md` | Each standup |
| `drafts\leadership-<Monday's date>.md` | Each weekly update |
| `drafts\radar-<date>.md` | Each radar run that found something |
| `drafts\<name>.previous.md` | The version before you ran it again |
| `radar-seen.txt` | Links the radar has already shown |

`log.txt` is plain text, one note per line, as `date time | type | note`:

```text
2026-12-29 12:47 | done | ran the integration design review with the client architecture team
2026-12-29 12:47 | decision | use Service Bus between order and billing
2026-12-30 12:47 | risk | test data is 1 week late and may delay system testing
2026-12-30 12:47 | ask | need approval for one more senior developer from January
```

You can fix or delete a note by editing this file.

**PowerShell also keeps what you type**, including `daily log "..."` lines, in the file shown by `(Get-PSReadLineOption).HistorySavePath`. For a sensitive note, type it straight into `log.txt` instead.

- The model, when used, runs on this PC.
- The radar requests the feed addresses and sends nothing about you or your notes.
- Nothing is emailed or posted for you.
- Before putting client information in it, check your employer's and client's policy on AI tools and on which PC may hold that data.

## Note types

| Note type | Standup | Weekly update |
| --- | --- | --- |
| `done` (default) | Yesterday or today | Progress this week |
| `decision`, `win` | Yesterday or today | Decisions and benefits |
| `next` | Today, as a plan | |
| `plan` | | Plan for next week |
| `risk` | | Risks and issues |
| `blocker` | Blockers, for 7 days | Risks and issues |
| `ask` | | Support needed |

`--date 2026-12-28` adds a note for an earlier day.

## The AI option

| Command | `--ai` adds |
| --- | --- |
| `daily update --ai` | A draft summary, included only if you type `y` |
| `daily standup --ai` | A condensed list when a repository has more than 4 commits |
| `daily radar --ai` | "Model's take" under each item |

It is off by default because of what testing on made-up notes showed:

| Task given to the model | What went wrong |
| --- | --- |
| Reword notes for leadership | "Waiting for access" became "the project will be delayed" |
| Summarize the week | Invented "73%" and "by half", and said one item caused another when it did not |
| Explain a news item | Turned "service tags" into "resource tags" |
| Condense commits | Gave 6 bullets when asked for 3, and on another run left out the unit tests |
| Pick the 3 notes that matter most | Chose a routine task over an architecture decision |

So read anything it writes against the source. A stronger model may do better; none has been tested. `--model <name>` picks another Ollama model. For another provider such as Azure OpenAI, change the client created in `daily-assistant/Writer.cs`.

Time taken here: 1 to 3 seconds without `--ai`, and 7 to 16 seconds for the standup and radar runs with it.

## If something goes wrong

| You see | Do this |
| --- | --- |
| `Cannot reach Ollama. Start the Ollama app, or leave out --ai.` | Start Ollama, or drop `--ai` |
| `Ollama does not have that model.` | Check the name with `ollama list`, then `ollama pull <model>` |
| `--status must be green, amber or red` | Use one of those three words |
| `No notes for the week of ...` | Add notes, or use `--last` |
| `Nothing new in the last 7 days.` | Add `--days 30` or `--all` |
| `Skipped repository ...` | Check the path, and that the folder is a git repository with `user.email` set |
| `Skipped feed ...` | That feed did not answer; the others are still shown |
| `Skipped a line I could not read in log.txt` | Fix that line so it reads `date time \| type \| note` |
| Real notes seem to be missing | A practice setting is still on: `Remove-Item Env:DAILY_HOME` |
| `daily` is not recognized | Open a new terminal, or check the line in your profile |
