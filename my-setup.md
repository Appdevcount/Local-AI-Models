# My setup

Checked on this PC: 2026-12-30.

## Hardware

| Part | Value |
| --- | --- |
| OS | Windows 10 Pro (build 19045) |
| CPU | Intel Core i3-8300T, 4 cores, 4 threads |
| RAM | 7.9 GB |
| GPU | Intel UHD Graphics 630 (integrated, shares system RAM) |
| Free disk | C: 29.8 GB, D: 167.7 GB, E: 131 GB |

## Software

- Ollama 0.40.26
- Models downloaded, with sizes from `ollama list`: `qwen2.5-coder:1.5b` (986 MB), `qwen3.5:0.8b-q8_0` (1.0 GB), `qwen3:1.7b` (1.4 GB), `qwen3.5:2b-q4_K_M` (1.9 GB)
- .NET SDK 11.0.101, used by the [C# agents](csharp-agents.md)
- VS Code 1.151.1 with Continue 2.0.0, configured for that model (see [vscode-integration.md](vscode-integration.md))
- Docker and WSL commands are present (not tested)

## Measured speed

One short run on 2026-12-30, so treat it as a rough figure.

| Model | Writing speed | Prompt reading speed | Memory used | Runs on | Context |
| --- | --- | --- | --- | --- | --- |
| `qwen2.5-coder:1.5b` | 19.8 tokens/s | 108 tokens/s | 1.2 GB | 100% CPU | 4096 |
| `qwen3.5:0.8b-q8_0` | 18.5 tokens/s | 96 tokens/s | 1.1 GB | 100% CPU | 4096 |
| `qwen3.5:2b-q4_K_M` | 11.5 tokens/s | 97 tokens/s | 1.6 GB | not checked | 4096 |

The `qwen3.5` rows are one run each on 2026-12-30: a 1,257-token prompt and a 150-token reply.

## What this means

Apart from the measurement above, these are estimates from the specs.

- There is no dedicated GPU, so plan on models running on the CPU.
- RAM is the main limit, because Windows and other apps use part of the 7.9 GB.
- Models of about 1B to 4B parameters, 4-bit quantized, are the realistic range.
- A 7B model at 4 bits may load, but expect it to be slow and tight on memory.
- Ollama stores models in `C:\Users\User\.ollama\models` here. C: has the least free space, so set the `OLLAMA_MODELS` environment variable to a folder on D: before downloading many models.
