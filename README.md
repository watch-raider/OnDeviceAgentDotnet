# LocalAI

An experiment in running small, edge-capable language models locally with **C#**, the **.NET** ecosystem and **[Ollama](https://ollama.com)** for model inference.

The sample scenario is an assistant for a logistics driver. The model calls read-only tools (daily summary, collections, deliveries) backed by a courier API, and the test project benchmarks how well different small models handle that tool calling.

## Why this exists

This project began as a Python app: LangChain and FastAPI on the backend, React on the frontend. Response speed was poor, so I rebuilt it in C#. I'm primarily a .NET developer, and the .NET ecosystem offers better performance and first-class AI abstractions through `Microsoft.Extensions.AI`.

## Tech stack

- .NET 10 (`net10.0`)
- [Microsoft.Extensions.AI](https://learn.microsoft.com/dotnet/ai/ai-extensions): `IChatClient`, function invocation and distributed caching middleware
- [OllamaSharp](https://github.com/awaescher/OllamaSharp): Ollama client
- OpenTelemetry (console exporter): optional tracing
- xUnit v3 on Microsoft.Testing.Platform: model benchmarks

## Project layout

```
Program.cs              Console chat loop wired to Ollama with tool calling
Model/
  DriverAppClient.cs    HTTP client for the driver API, session state, tool output shaping
  DriverTools.cs        Read-only tools exposed to the model
Tests/
  DriverTests.cs        Speed and accuracy benchmark across Ollama models
```

### Design notes for small models

- The model only supplies arguments it could plausibly know (such as IDs). The token and coordinates are injected by `DriverApiClient`.
- Login is deliberately not a tool, because it handles a password.
- Tool descriptions are short and imperative.
- API responses are projected, null-stripped and capped (`ToolOutput.Shape`) to protect the small context window.
- Chat history is trimmed by whole turns, so a tool call is never separated from its result.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Ollama](https://ollama.com/download) running locally (default `http://localhost:11434`)
- At least one tool-capable model pulled, for example:

```bash
ollama pull gemma4:e2b-it-q4_K_M
```

## Running the app

Store your settings with [.NET user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (kept outside the project folder, so they can't be committed):

```bash
dotnet user-secrets set API_BASE "https://your-driver-api.example.com/"
dotnet user-secrets set DRIVER_TOKEN "your-session-token"
dotnet run
```

Type a prompt and press Enter; type `exit` to quit. The model is set in [Program.cs](Program.cs).

| Setting        | Purpose              |
| -------------- | -------------------- |
| `API_BASE`     | Driver API base URL  |
| `DRIVER_TOKEN` | Driver session token |

Environment variables with the same names override user secrets.

## Running the benchmarks

The benchmarks replace the driver API with a fake handler, so results depend only on the model.

```bash
dotnet test --filter-trait "Category=Benchmark"
```

Models that are not pulled, or that don't advertise the `tools` capability, are skipped.

| Variable             | Purpose                                         | Default                         |
| -------------------- | ----------------------------------------------- | ------------------------------- |
| `OLLAMA_URL`         | Ollama endpoint                                 | `http://localhost:11434`        |
| `BENCH_MODELS`       | Comma-separated model tags                      | list in `DriverTests.cs`        |
| `BENCH_RUNS`         | Measured repetitions per scenario               | `3`                             |
| `BENCH_MIN_ACCURACY` | Minimum pass rate (0-1); 0 means report only    | `0`                             |
| `BENCH_OUTPUT`       | Markdown report path                            | `benchmark-results.md`          |

Default models: `ministral-3:3b-instruct-2512-q4_K_M`, `gemma4:e2b-it-q4_K_M`, `granite4.2:3b-q4_K_M`, `qwen3.5:2b`.

## Configuration note

Credentials such as the session token live in user secrets, not in the repository.
