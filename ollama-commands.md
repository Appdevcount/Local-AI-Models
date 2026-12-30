# Ollama command reference

For Ollama 0.40.26 on Windows. Checked 2026-12-30. [How this was checked](#sources-and-checks).

`<model>` means a name such as `qwen2.5-coder:1.5b` (`name:tag`). Browse models at <https://ollama.com/library>.

**Contents:** [How it fits together](#how-it-fits-together) · [Everyday](#everyday-commands) · [Stopping](#stopping) · [Choosing a model](#choosing-a-model) · [All commands](#all-commands) · [run options](#run-options) · [Files and scripts](#files-and-scripts-powershell) · [Inside a chat](#inside-a-chat) · [Custom models](#custom-models-modelfile) · [Settings](#settings-environment-variables) · [Move models](#move-models-to-another-drive) · [API](#local-api) · [Troubleshooting](#files-updates-and-troubleshooting) · [Try a new model](#try-a-new-model)

For VS Code setup, see [vscode-integration.md](vscode-integration.md).

## How it fits together

- Ollama is the program and local server. A model, such as Qwen2.5-Coder, is what it runs.
- **Downloaded is not loaded.** `ollama list` shows models on disk; `ollama ps` shows models in memory.
- The Windows app runs the server in the background at `http://localhost:11434`, so you don't normally need `ollama serve`.

To check that it's working:

```powershell
ollama --version
Invoke-RestMethod http://localhost:11434    # replies "Ollama is running"
```

Install from <https://ollama.com/download> (Windows 10 22H2 or newer). If the server doesn't reply, start Ollama from the Start menu.

## Everyday commands

| I want to | Command |
| --- | --- |
| Download a model, or update one | `ollama pull <model>` |
| Chat with it (downloads if missing) | `ollama run <model>` |
| Ask one question and exit | `ollama run <model> "Why is the sky blue?"` |
| Leave a chat | `/bye` or Ctrl+D |
| See downloaded models | `ollama list` |
| See what's loaded in memory | `ollama ps` |
| Unload a model to free RAM | `ollama stop <model>` |
| Delete a model | `ollama rm <model>` |
| Get help on any command | `ollama <command> --help` |

## Stopping

| Goal | Do this | What happens |
| --- | --- | --- |
| Leave the chat | `/bye` | The server keeps running, and the model stays loaded for a while |
| Free the memory | `ollama stop <model>` | The model unloads but stays on disk |
| Shut Ollama down | Right-click its taskbar icon > Quit | The server stops |
| Stop a server you started with `ollama serve` | Ctrl+C in that terminal | That server stops |

Last resort, which can cut off requests in progress:

```powershell
Get-Process ollama*, llama-server -ErrorAction SilentlyContinue | Stop-Process
```

The model is held by `llama-server`, which `ollama*` alone does not match.

## Choosing a model

| Tag | Download | On this PC |
| --- | --- | --- |
| `qwen2.5-coder:1.5b` | 986 MB | Installed; used 1.2 GB when loaded |
| `qwen2.5-coder:3b` | 1.9 GB | Worth trying with other apps closed (estimate) |
| `qwen2.5-coder:7b` | 4.7 GB | Tight on 8 GB (estimate) |

Sizes are from the [library page](https://ollama.com/library/qwen2.5-coder/tags), 2026-12-30.

- Include the tag. `qwen2.5-coder` with no tag means `latest`, which is the 7b.
- A model needs more memory than its download size, and Windows and your editor need RAM too.
- For chat and instructions, avoid tags ending in `-base`.

## All commands

| Command | What it does |
| --- | --- |
| `ollama run <model> [prompt]` | Run a model, as a chat or a single prompt |
| `ollama pull <model>` | Download a model |
| `ollama list` (or `ls`) | List downloaded models |
| `ollama ps` | List loaded models, with memory use, CPU/GPU split and context length |
| `ollama stop <model>` | Unload a running model |
| `ollama rm <model> [<model>...]` | Delete one or more models |
| `ollama cp <source> <destination>` | Copy a model under a new name |
| `ollama show <model>` | Show size, context length, quantization, capabilities and license |
| `ollama create <name> -f <Modelfile>` | Build a custom model |
| `ollama serve` (or `start`) | Start the server by hand |
| `ollama launch [app]` | Set up and open a coding tool or agent with an Ollama model |
| `ollama signin` / `ollama signout` | Sign in to or out of ollama.com |
| `ollama push <model>` | **Upload** a model to a registry |
| `ollama --version` | Show the version |

`show` takes one of `--modelfile`, `--parameters`, `--system`, `--template`, `--license`, or `-v` for full detail.

`create` can also shrink a Safetensors model with `-q <level>` (`--quantize`).

### `ollama launch`

Supported names include `claude`, `codex`, `opencode`, `vscode`, `copilot`, `cline`, `droid` and `qwen`. Run `ollama launch --help` for the full list.

```powershell
ollama launch                          # menu
ollama launch vscode --model <model>
ollama launch vscode --config          # configure without opening
ollama launch codex --restore          # put the tool's default settings back
```

On this PC, expect coding agents to work poorly: [Ollama recommends](https://docs.ollama.com/context-length) at least 64,000 tokens of context for them, and the default here is 4,096.

## `run` options

| Option | Effect |
| --- | --- |
| `--verbose` | Show timings and tokens per second |
| `--keepalive 30m` | How long the model stays loaded afterwards |
| `--format json` | Ask for JSON output |
| `--think` / `--think=false` | Turn thinking on or off, for models that support it |
| `--hidethinking` | Hide the thinking text |
| `--nowordwrap` | Don't wrap lines |
| `-x` | Experimental chat interface |
| `--dimensions <n>`, `--truncate=false` | Embedding models only |
| `--ask`, `--choice`, `--level` | Decision models only |
| `--voice <name>` | Speech models only |

## Files and scripts (PowerShell)

PowerShell does not support the `< file.txt` form shown in Ollama's help. Pipe the file in instead:

```powershell
Get-Content .\script.py -Raw | ollama run <model> "Find the bug in this code."
```

For files with non-English characters in Windows PowerShell 5.1, set the encoding first:

```powershell
$OutputEncoding = [System.Text.Encoding]::UTF8
Get-Content .\notes.txt -Raw -Encoding UTF8 | ollama run <model> "Summarize this."
```

Images work only with vision models (`ollama show <model>` lists capabilities). Put the path in the prompt:

```powershell
ollama run <vision-model> "What's in this image? C:\path\to\photo.png"
```

## Inside a chat

Type these at the `>>>` prompt.

| Command | Effect |
| --- | --- |
| `/?` or `/help` | Help |
| `/? shortcuts` | Keyboard shortcuts |
| `/bye` | Exit |
| `/clear` | Forget the conversation so far |
| `/load <model>` | Switch to another model or a saved session |
| `/save <name>` | Save the current session as a model |
| `/show info` | Model details |
| `/show modelfile`, `parameters`, `system`, `template`, `license` | Show that part of the model |
| `/set system <text>` | Set the system message |
| `/set parameter <name> <value>` | Change a setting (see below) |
| `/set verbose` / `/set quiet` | Show or hide timings |
| `/set think` / `/set nothink` | Thinking on or off |
| `/set format json` / `/set noformat` | JSON output on or off |
| `/set history` / `/set nohistory` | Command history on or off |
| `/set wordwrap` / `/set nowordwrap` | Line wrapping on or off |

For text over several lines, start and end with `"""`:

```
>>> """First line
... second line
... """
```

| Shortcut | Effect |
| --- | --- |
| Ctrl+C | Stop the reply |
| Ctrl+D | Exit |
| Ctrl+G | Write the prompt in an editor |
| Ctrl+A / Ctrl+E | Go to start / end of line |
| Ctrl+U / Ctrl+K | Delete before / after the cursor |
| Ctrl+L | Clear the screen |

### Parameters

Use with `/set parameter` in a chat, `PARAMETER` in a Modelfile, or `options` in the API. Defaults are [from the docs](https://docs.ollama.com/modelfile); a model can override them.

| Name | Meaning | Default |
| --- | --- | --- |
| `temperature` | Higher is more varied, lower more predictable | 0.8 |
| `num_ctx` | Context length in tokens. More uses more RAM | 4096 on this PC |
| `num_predict` | Maximum tokens in a reply | -1 (no limit) |
| `top_k` | Choose from the k most likely tokens | 40 |
| `top_p` | Choose from tokens up to this total probability | 0.9 |
| `min_p` | Drop tokens below this relative probability | 0.0 |
| `repeat_penalty` | Penalty for repeating | 1.0 (off) |
| `repeat_last_n` | How far back to check for repeats | 64 |
| `seed` | Fixed random seed | 0 |
| `stop` | Text that ends the reply | none |
| `num_gpu` | Layers to send to the GPU | automatic |

## Custom models (Modelfile)

A Modelfile saves a base model with your own instructions and settings. Create a text file named `Modelfile`:

```
FROM qwen2.5-coder:1.5b
PARAMETER temperature 0.2
PARAMETER num_ctx 4096
SYSTEM """You are a concise coding assistant."""
```

Then:

```powershell
ollama create my-coder -f .\Modelfile
ollama run my-coder
ollama show my-coder --modelfile   # check it
ollama rm my-coder                 # remove it
```

`FROM` also accepts a `.gguf` file path, such as `FROM .\model.gguf`. Other instructions: `TEMPLATE`, `MESSAGE`, `LICENSE`. See the [Modelfile docs](https://docs.ollama.com/modelfile).

## Settings (environment variables)

| Variable | Effect | Default |
| --- | --- | --- |
| `OLLAMA_MODELS` | Folder where models are stored | `%USERPROFILE%\.ollama\models` |
| `OLLAMA_CONTEXT_LENGTH` | Default context length | 4k, 32k or 256k by GPU memory |
| `OLLAMA_KEEP_ALIVE` | How long a model stays loaded | `5m` |
| `OLLAMA_HOST` | Server address | `127.0.0.1:11434` |
| `OLLAMA_NUM_PARALLEL` | Requests handled at once per model | backend default |
| `OLLAMA_MAX_LOADED_MODELS` | Models loaded at once | automatic |
| `OLLAMA_MAX_QUEUE` | Requests allowed to wait | 512 |
| `OLLAMA_NO_CLOUD` | `1` turns off cloud models and web search | off |
| `OLLAMA_FLASH_ATTENTION` | Flash attention on or off | automatic |
| `OLLAMA_KV_CACHE_TYPE` | `q8_0` or `q4_0` uses less memory for context (needs flash attention) | `f16` |
| `OLLAMA_IGPU_ENABLE` | Use an integrated GPU (not tried on this PC) | |
| `OLLAMA_DEBUG` | `1` writes more detail to the log | off |
| `OLLAMA_ORIGINS` | Extra web origins allowed to call the API | local only |
| `OLLAMA_EDITOR` | Editor opened by Ctrl+G | |
| `OLLAMA_NOHISTORY` | Don't keep chat input history | off |

`ollama serve --help` lists the rest.

**Set one permanently**, then quit Ollama from its taskbar icon, start it again and open a new terminal:

```powershell
[Environment]::SetEnvironmentVariable('OLLAMA_KEEP_ALIVE', '30m', 'User')
```

To remove it, run the same line with `$null` in place of `'30m'`.

**Keep prompts on this PC:** models run locally by default. Cloud models run on Ollama's servers, so set `OLLAMA_NO_CLOUD` to `1` if you want them unavailable.

## Move models to another drive

C: is short of space on this PC. These steps have not been tried here.

1. Quit Ollama from its taskbar icon.
2. Move `C:\Users\User\.ollama\models` to `D:\OllamaModels`.
3. Point Ollama at it:
   ```powershell
   [Environment]::SetEnvironmentVariable('OLLAMA_MODELS', 'D:\OllamaModels', 'User')
   ```
   The Ollama app's Settings window also has a "Model location" option.
4. Start Ollama, open a new terminal, and check with `ollama list`.

## Local API

The server listens at `http://localhost:11434`. In Windows PowerShell, `curl` is not the real curl, so use `Invoke-RestMethod`:

```powershell
$body = @{
  model    = 'qwen2.5-coder:1.5b'
  messages = @(@{ role = 'user'; content = 'What is 2+2?' })
  stream   = $false
} | ConvertTo-Json -Depth 5

(Invoke-RestMethod -Method Post -Uri http://localhost:11434/api/chat -Body $body -ContentType 'application/json').message.content
```

| Endpoint | Use |
| --- | --- |
| `POST /api/chat` | Chat with message history |
| `POST /api/generate` | Single prompt (`prompt` in, `response` out) |
| `GET /api/tags` | List downloaded models |
| `GET /api/ps` | List models loaded in memory |
| `GET /api/version` | Server version |
| `http://localhost:11434/v1` | Base URL for tools that expect an OpenAI-style API |

For a conversation, send the earlier user and assistant messages in `messages` along with the new question.

Add `keep_alive = 0` to a request to unload the model straight afterwards, or `-1` to keep it loaded.

## Files, updates and troubleshooting

| Item | Location or action |
| --- | --- |
| Server log | `%LOCALAPPDATA%\Ollama\server.log` |
| App log | `%LOCALAPPDATA%\Ollama\app.log` |
| Program | `%LOCALAPPDATA%\Programs\Ollama` |
| Models | `%USERPROFILE%\.ollama\models` |
| Update | Automatic; click the taskbar icon, then "Restart to update" |
| Stop starting with Windows | Task Manager > Startup apps > Ollama > Disable |
| Uninstall | Windows Settings > Apps. Models moved with `OLLAMA_MODELS` are not removed |

```powershell
Get-Content "$env:LOCALAPPDATA\Ollama\server.log" -Tail 50   # recent log lines
```

| Problem | Try |
| --- | --- |
| `ollama` is not recognized | Open a new PowerShell window; if that fails, reinstall |
| Connection refused on port 11434 | Start Ollama from the Start menu |
| Model not found | Check the exact tag with `ollama list`, then `ollama pull <model>` |
| Out of memory | Use a smaller model or `num_ctx`; unload others with `ollama stop` |
| `ollama serve` says the address is in use | The server is already running; you don't need `serve` |
| Slow, or the PC freezes | Use a smaller model, lower `num_ctx`, close other apps |
| Slow first reply | The model is loading; raise `OLLAMA_KEEP_ALIVE` |
| A new setting has no effect | Quit Ollama fully, start it again, open a new terminal |

## Try a new model

1. Find the exact tag at <https://ollama.com/library>, and check it is not a cloud model.
2. Compare its size with your free RAM and disk space.
3. `ollama pull <model>`
4. `ollama run <model> --verbose`, ask something simple, then `/bye`.
5. `ollama ps` to see memory use and CPU/GPU split.
6. If you keep it, use the same tag in your editor's config and note its speed in [my-setup.md](my-setup.md).
7. `ollama stop <model>`, or `ollama rm <model>` to reclaim the disk space.

## Sources and checks

Merges a "Windows 11 Operations Manual" for Ollama that you supplied on 2026-12-30. This PC runs Windows 10.

- **Run on this PC:** `list`, `ps`, `show`, `stop`, `cp`, `rm`, `create`, piping a file into `run`, `run --verbose`, `keep_alive`, and `/api/generate`, `/api/chat`, `/api/tags`, `/api/ps`, `/api/version`.
- **Not run:** the force-stop command. The process names in it were checked here.
- **From the installed program's `--help`:** command names, flags and environment variables.
- **From text inside the installed program, not tried in a live chat:** the `/` commands and shortcuts.
- **From the official docs, not tried here:** parameter defaults, images, multi-line input, file locations, updating and uninstalling. The docs follow the latest release: [CLI](https://docs.ollama.com/cli) · [FAQ](https://docs.ollama.com/faq) · [Windows](https://docs.ollama.com/windows) · [Modelfile](https://docs.ollama.com/modelfile) · [Context length](https://docs.ollama.com/context-length) · [API](https://docs.ollama.com/api)
- **General Windows knowledge, not tried here:** setting variables with PowerShell, the encoding tip and the troubleshooting table.
