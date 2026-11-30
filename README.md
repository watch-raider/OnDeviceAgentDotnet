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
src/
  DriverAgent.Core/     Shared library used by the console app (and the planned MAUI app)
    DriverAppClient.cs      HTTP client for the driver API, session state, login, tool output shaping
    DriverApiExceptions.cs  Authentication, connection and API error types
    DriverTools.cs          Read-only tools exposed to the model
    DriverChatClientFactory.cs  Ollama chat client with function invocation and caching
    DriverChatSession.cs    System prompt, chat options, turn-trimmed history, streaming
    DriverAgentOptions.cs   API base URL, Ollama URL, model and history size
  LocalAI/              Console chat loop (user secrets, optional OpenTelemetry)
  DriverAgent.Maui/     .NET MAUI desktop app (Mac Catalyst; Windows head untested)
    Services/             Settings, device identity, page navigation
    ViewModels/           LoginViewModel, ChatViewModel (CommunityToolkit.Mvvm)
    Views/                LoginPage and ChatPage
    Models/               Chat message model
Tests/
  DriverTests.cs        Speed and accuracy benchmark across Ollama models
  DriverChatSessionTests.cs  Unit tests for history trimming and failed turns
  DriverApiClientTests.cs    Unit tests for login, error mapping and expired sessions
```

### Design notes for small models

- The model only supplies arguments it could plausibly know (such as IDs). The token and coordinates are injected by `DriverApiClient`.
- Login is deliberately not a tool, because it handles a password.
- Tool descriptions are short and imperative.
- API responses are projected, null-stripped and capped (`ToolOutput.Shape`) to protect the small context window.
- Chat history is trimmed by whole turns, so a tool call is never separated from its result. A turn that is cancelled or fails is dropped from the history.
- Errors are typed so a host can react: `DriverAuthenticationException` (rejected credentials, signed out, or an expired token), `DriverConnectionException` (service unreachable or timed out) and `DriverApiException` (other API errors). The driver API reports an unknown or expired token as HTTP 500 with an `Unknown driver` fault, not 401, and both forms are treated as authentication failures. `DriverChatSession.StreamAsync` throws `DriverAuthenticationException` when a tool is rejected, because `FunctionInvokingChatClient` would otherwise hide the failure from the caller.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Ollama](https://ollama.com/download) running locally (default `http://localhost:11434`)
- At least one tool-capable model pulled, for example:

```bash
ollama pull gemma4:e2b-it-q4_K_M
```

### MAUI app (Mac Catalyst)

- [global.json](global.json) pins .NET SDK **10.0.201**, whose Mac Catalyst 26.4 workload works with Xcode 26.x. Newer SDKs use the 27.x packs, which need Xcode 27 (not available on Intel Macs). Install that SDK and the workload with `dotnet workload install maui-maccatalyst` while it is active.
- The Mac Catalyst 26.4 packs check for exactly Xcode 26.4, so [DriverAgent.Maui.csproj](src/DriverAgent.Maui/DriverAgent.Maui.csproj) sets `ValidateXcodeVersion` to `false` to allow a newer 26.x. Remove that once you move to a matching Xcode.
- Plain HTTP (App Transport Security) differs by configuration. Debug builds merge `Info.Debug.plist`, which allows any HTTP load, because the driver API is plain HTTP and its host is a secret. Release builds merge `Info.Release.plist`, which allows plain HTTP to localhost only (Ollama). The two plists must not be combined: with `NSAllowsLocalNetworking` present, macOS stops honouring `NSAllowsArbitraryLoads`.
- Debug builds run **without App Sandbox** (`Entitlements.Debug.plist`), so they can read the same user secrets file as the console app. A sandboxed app sees a container folder as its home directory and can't find it. Release uses the sandboxed `Entitlements.plist`; a Release build is unsigned until you sign it for packaging.
- Settings: `AppSettings` resolves `ApiBase`, `OllamaUrl` and `Model` from Preferences first, then (Debug only) the console app's user secrets `API_BASE`, `OLLAMA_URL` and `OLLAMA_MODEL`, then the defaults in `DriverAgentOptions`. The driver token is never stored: login keeps it in memory.
- After changing a plist or entitlements file, build with `--no-incremental`: an incremental build can leave the merged `Info.plist` without them.

```bash
dotnet build src/DriverAgent.Maui
open "src/DriverAgent.Maui/bin/Debug/net10.0-maccatalyst/maccatalyst-x64/Driver Assistant.app"
```

The app opens on a login page (driver number and password) and then a chat page. Chat history and the session token are kept in memory only, so signing out, or an expired session, returns to the login page and clears them. Debug builds show a **Use dev token** button on the login page when `DRIVER_TOKEN` is in the user secrets, which skips the password.

## Running the app

Store your settings with [.NET user secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) (kept outside the project folder, so they can't be committed):

```bash
dotnet user-secrets set API_BASE "https://your-driver-api.example.com/" --project src/LocalAI
dotnet user-secrets set DRIVER_TOKEN "your-session-token" --project src/LocalAI
dotnet run --project src/LocalAI
```

Type a prompt and press Enter; type `exit` to quit.

| Setting        | Purpose                                   | Default                  |
| -------------- | ----------------------------------------- | ------------------------ |
| `API_BASE`     | Driver API base URL                       | required                 |
| `DRIVER_TOKEN` | Driver session token                      | required                 |
| `OLLAMA_URL`   | Ollama endpoint                           | `http://localhost:11434` |
| `OLLAMA_MODEL` | Ollama model tag                          | `gemma4:e2b-it-q4_K_M`   |

Environment variables with the same names override user secrets.

## Running the benchmarks

The benchmarks replace the driver API with a fake handler, so results depend only on the model.

```bash
dotnet test --project Tests/LocalAI.Tests.csproj --filter-trait "Category=Benchmark"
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
