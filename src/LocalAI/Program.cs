using DriverAgent;
using Microsoft.Extensions.Configuration;
using OpenTelemetry.Trace;

// User secrets first, environment variables override (e.g. in CI).
var config = new ConfigurationBuilder()
    .AddUserSecrets<Program>()
    .AddEnvironmentVariables()
    .Build();

var apiBase = config["API_BASE"]
    ?? throw new InvalidOperationException("API_BASE is not set. Run: dotnet user-secrets set API_BASE <url> --project src/LocalAI");
var apiToken = config["DRIVER_TOKEN"]
    ?? throw new InvalidOperationException("DRIVER_TOKEN is not set. Run: dotnet user-secrets set DRIVER_TOKEN <token> --project src/LocalAI");

var options = new DriverAgentOptions { ApiBase = apiBase };
if (config["OLLAMA_URL"] is { } ollamaUrl) options.OllamaUrl = ollamaUrl;
if (config["OLLAMA_MODEL"] is { } ollamaModel) options.Model = ollamaModel;

var session = new DriverSession
{
    Token = apiToken,
    Latitude = 0.0,
    Longitude = 0.0,
};

var api = new DriverApiClient(new HttpClient { BaseAddress = new Uri(options.ApiBase) }, session);
var tools = new DriverTools(api).Create();

string sourceName = Guid.NewGuid().ToString();
TracerProvider tracerProvider = OpenTelemetry.Sdk.CreateTracerProviderBuilder()
    .AddSource(sourceName)
    .AddConsoleExporter()
    .Build();

var chat = DriverChatSession.Create(options, tools, configureClient: builder =>
{
    // builder.UseOpenTelemetry(sourceName: sourceName, configure: c => c.EnableSensitiveData = true);
});

chat.ToolInvoked += invocation =>
    Console.WriteLine($"[invoking] {invocation.Name} args: {string.Join(", ", invocation.Arguments.Select(a => $"{a.Key}={a.Value}"))}");

while (true)
{
    Console.WriteLine("Your prompt:");
    var userPrompt = Console.ReadLine();
    if (userPrompt == null || userPrompt.Trim().ToLower() == "exit") break;

    Console.WriteLine("AI Response:");
    try
    {
        await foreach (var update in chat.StreamAsync(userPrompt))
        {
            Console.Write(update.Text);
        }
    }
    catch (DriverAuthenticationException ex)
    {
        Console.WriteLine($"{ex.Message} Update DRIVER_TOKEN and restart.");
        break;
    }
    Console.WriteLine();
}
