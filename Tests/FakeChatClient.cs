using Microsoft.Extensions.AI;

namespace LocalAI.Tests;

/// <summary>A scripted <see cref="IChatClient"/>, so tests need no Ollama.</summary>
internal sealed class FakeChatClient(Func<IList<ChatMessage>, IAsyncEnumerable<ChatResponseUpdate>> stream) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        stream(messages.ToList());

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose() { }
}
