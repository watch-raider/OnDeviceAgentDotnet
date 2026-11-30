using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace DriverAgent;

/// <summary>
/// One driver conversation: system prompt, chat options, and a history trimmed by whole turns.
/// </summary>
public sealed class DriverChatSession
{
    public const string SystemPrompt =
        "You are an assistant for a logistics driver. Use the provided tools to look up " +
        "the driver's data. Never invent IDs; if an ID is missing, ask the driver. Keep answers short.";

    private readonly IChatClient _client;
    private readonly ChatOptions _options;
    private readonly int _maxTurns;
    private readonly List<ChatMessage> _history = [new(ChatRole.System, SystemPrompt)];

    public DriverChatSession(IChatClient client, IList<AITool> tools, int maxTurns = 6)
    {
        _client = client;
        _maxTurns = maxTurns;
        _options = new ChatOptions
        {
            Tools = tools,
            Temperature = 0.1f,
            MaxOutputTokens = 250,
            AllowMultipleToolCalls = true,
            RawRepresentationFactory = _ => new OllamaSharp.Models.Chat.ChatRequest { Think = false }
        };
    }

    /// <summary>Raised before each tool call runs.</summary>
    public event Action<ToolInvocation>? ToolInvoked;

    public IReadOnlyList<ChatMessage> History => _history;

    public static DriverChatSession Create(
        DriverAgentOptions options,
        IList<AITool> tools,
        Action<ChatClientBuilder>? configureClient = null)
    {
        DriverChatSession? session = null;
        var client = DriverChatClientFactory.Create(options, invocation => session?.ToolInvoked?.Invoke(invocation), configureClient);
        session = new DriverChatSession(client, tools, options.MaxTurns);
        return session;
    }

    /// <summary>
    /// Streams the reply to <paramref name="userText"/>. If the stream is cancelled, faults or is
    /// abandoned before it completes, this turn is dropped from the history so no tool call is left
    /// without its result.
    /// </summary>
    public async IAsyncEnumerable<ChatResponseUpdate> StreamAsync(
        string userText,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        _history.Add(new ChatMessage(ChatRole.User, userText));
        TrimHistory(_history, _maxTurns);
        var turnStart = _history.Count - 1;

        var updates = new List<ChatResponseUpdate>();
        var completed = false;
        try
        {
            await foreach (var update in _client.GetStreamingResponseAsync(_history, _options, cancellationToken))
            {
                updates.Add(update);
                yield return update;
            }

            // Adds the assistant tool-call messages, the tool results and the final answer.
            _history.AddMessages(updates);
            completed = true;
        }
        finally
        {
            if (!completed)
                _history.RemoveRange(turnStart, _history.Count - turnStart);
        }
    }

    public void Clear() => _history.RemoveRange(1, _history.Count - 1);

    // Drops whole turns, oldest first, so a tool call is never separated from its result.
    internal static void TrimHistory(List<ChatMessage> history, int maxTurns)
    {
        while (history.Count(m => m.Role == ChatRole.User) > maxTurns)
        {
            var secondUser = history.FindIndex(2, m => m.Role == ChatRole.User);
            if (secondUser < 0) break;
            history.RemoveRange(1, secondUser - 1); // index 0 is the system prompt
        }
    }
}
