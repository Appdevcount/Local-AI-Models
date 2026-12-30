# Local models in VS Code

Checked 2026-12-30. This PC has VS Code 1.151.1.

## Where things stand

You have **Continue 2.0.0** installed, set to use `qwen2.5-coder:1.5b` for chat, edit, apply and autocomplete.

**Continue is no longer maintained.** It [was acquired by Cursor](https://www.continue.dev/), its [repository is read-only](https://github.com/continuedev/continue), and 2.0.0 is the final release. You can keep using it, but don't expect fixes.

| | Continue 2.0.0 | [Ollama extension](https://docs.ollama.com/integrations/vscode) |
| --- | --- | --- |
| Chat | Yes | Yes, in VS Code Chat |
| Autocomplete as you type | Yes | Not offered in its docs |
| Maintained | No | Ollama's current official extension |
| Context length | Adjustable | Docs ask for at least 64k, more than `qwen2.5-coder` supports (32K) |

**Suggestion:** keep Continue for now, since it is already set up and offers autocomplete.

## Continue setup

Config file: `%USERPROFILE%\.continue\config.yaml`

```yaml
name: Main Config
version: 1.0.0
schema: v1
models:
  - name: Qwen2.5-Coder 1.5B
    provider: ollama
    model: qwen2.5-coder:1.5b
    apiBase: http://localhost:11434   # optional for a local server
    roles:
      - autocomplete
      - chat
      - edit
      - apply
```

1. `ollama pull qwen2.5-coder:1.5b`
2. Save the file and choose the model in Continue.
3. Test **Chat** mode first.
4. Turn on autocomplete in Continue's settings, then type a method signature and watch for a suggestion.

Indent with spaces, not tabs. `models: []` means an empty list, so don't put items under it.

### Use Chat mode, not Agent mode

Small models may answer with tool-call JSON instead of normal text. Tested on this PC through the API: offered one file-reading tool and sent "hi", `qwen2.5-coder:1.5b` replied with JSON as plain text in 3 of 3 tries, for example `{"name": "greet", "arguments": {"message": "hi"}}`.

`ollama show` lists `tools` for this model, so that label does not guarantee Agent mode will work.

### Memory

- Using one model for chat and autocomplete avoids loading two.
- Continue keeps an Ollama model loaded for [30 minutes by default](https://docs.continue.dev/reference). `ollama stop qwen2.5-coder:1.5b` frees the memory sooner.
- If you see "model requires more system memory", lower the context length by adding this under the model:

```yaml
    defaultCompletionOptions:
      contextLength: 2048
```

## Ollama extension

Needs VS Code 1.127 or newer. Local models need no sign-in.

1. Install **Ollama** (`Ollama.ollama`) from the Marketplace.
2. Open VS Code Chat and pick a model from the **Ollama** section of the model picker.
3. If a model is missing, run **Ollama: Refresh Models** from the Command Palette. **Ollama: Diagnose Models** shows what went wrong.

## Sources

- [Ollama: VS Code](https://docs.ollama.com/integrations/vscode)
- [Continue: Ollama provider](https://docs.continue.dev/customize/model-providers/top-level/ollama) and [config reference](https://docs.continue.dev/reference)
- Your "Windows 11 Operations Manual", for the setup steps and tips

Neither extension was tried inside VS Code for this note.
