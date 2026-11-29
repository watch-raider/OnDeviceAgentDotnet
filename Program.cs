using DriverAgent;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using OllamaSharp;
using OpenTelemetry.Trace;

// User secrets first, environment variables override (e.g. in CI).
var config = new ConfigurationBuilder()
    .AddUserSecrets<DriverSession>()
    .AddEnvironmentVariables()
    .Build();

var apiBase = config["API_BASE"]
    ?? throw new InvalidOperationException("API_BASE is not set. Run: dotnet user-secrets set API_BASE <url>");
var apiToken = config["DRIVER_TOKEN"]
    ?? throw new InvalidOperationException("DRIVER_TOKEN is not set. Run: dotnet user-secrets set DRIVER_TOKEN <token>");

var session = new DriverSession
{
    Token = apiToken,
    Latitude = 0.0,
    Longitude = 0.0,
};

var api = new DriverApiClient(new HttpClient { BaseAddress = new Uri(apiBase) }, session);
var readTools = new DriverTools(api).Create();

var chatOptions = new ChatOptions
{
    Tools = readTools,
    Temperature = 0.1f,
    MaxOutputTokens = 250,
    AllowMultipleToolCalls = true,
    RawRepresentationFactory = _ => new OllamaSharp.Models.Chat.ChatRequest { Think = false }
};

string sourceName = Guid.NewGuid().ToString();
TracerProvider tracerProvider = OpenTelemetry.Sdk.CreateTracerProviderBuilder()
    .AddSource(sourceName)
    .AddConsoleExporter()
    .Build();

IChatClient client = new ChatClientBuilder(new OllamaApiClient(new Uri("http://localhost:11434"), "gemma4:e2b-it-q4_K_M"))
    .UseFunctionInvocation(configure: c =>
    {
        c.FunctionInvoker = async (context, ct) =>
        {
            Console.WriteLine($"[invoking] {context.Function.Name} args: {string.Join(", ", context.Arguments.Select(a => $"{a.Key}={a.Value}"))}");
            var result = await context.Function.InvokeAsync(context.Arguments, ct);
            // Console.WriteLine($"[result] {result}");
            return result;
        };
    })
    .UseDistributedCache(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())))
    // .UseOpenTelemetry(sourceName: sourceName, configure: c => c.EnableSensitiveData = true)
    .Build();

// Start the conversation with context for the AI model
List<ChatMessage> chatHistory = new(
    [
        // System prompt to provide context for the AI model
        new ChatMessage(
            ChatRole.System, 
            "You are an assistant for a logistics driver. Use the provided tools to look up " +
            "the driver's data. Never invent IDs; if an ID is missing, ask the driver. Keep answers short."
        )
    ]
);

const int MaxTurns = 6; // user turns kept, including the current one

while (true)
{
    Console.WriteLine("Your prompt:");
    var userPrompt = Console.ReadLine();
    if (userPrompt == null || userPrompt.Trim().ToLower() == "exit") break;

    chatHistory.Add(new ChatMessage(ChatRole.User, userPrompt));
    TrimHistory(chatHistory, MaxTurns);

    Console.WriteLine("AI Response:");
    var updates = new List<ChatResponseUpdate>();
    await foreach (var update in client.GetStreamingResponseAsync(chatHistory, chatOptions))
    {
        Console.Write(update.Text);
        updates.Add(update);
    }
    Console.WriteLine();

    // Adds the assistant tool-call messages, the tool results and the final answer.
    chatHistory.AddMessages(updates);
}

// Drops whole turns, oldest first, so a tool call is never separated from its result.
static void TrimHistory(List<ChatMessage> history, int maxTurns)
{
    while (history.Count(m => m.Role == ChatRole.User) > maxTurns)
    {
        var secondUser = history.FindIndex(2, m => m.Role == ChatRole.User);
        if (secondUser < 0) break;
        history.RemoveRange(1, secondUser - 1); // index 0 is the system prompt
    }
}