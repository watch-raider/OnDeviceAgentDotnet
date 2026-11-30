using DriverAgent;
using Microsoft.Extensions.AI;
using Xunit;

namespace LocalAI.Tests;

public class DriverChatSessionTests
{
    [Fact]
    public async Task Completed_turn_adds_user_and_assistant_messages()
    {
        var session = new DriverChatSession(new FakeChatClient(_ => Stream(Text("Hel"), Text("lo"))), []);

        await Drain(session.StreamAsync("hi", TestContext.Current.CancellationToken));

        Assert.Collection(session.History,
            m => Assert.Equal(ChatRole.System, m.Role),
            m => Assert.Equal("hi", m.Text),
            m => Assert.Equal("Hello", m.Text));
    }

    [Fact]
    public async Task Trimming_drops_whole_turns_so_tool_calls_keep_their_results()
    {
        var turn = 0;
        var session = new DriverChatSession(new FakeChatClient(_ =>
        {
            var id = $"call{++turn}";
            return Stream(
                new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent(id, "get_deliveries")]),
                new ChatResponseUpdate(ChatRole.Tool, [new FunctionResultContent(id, "ok")]),
                Text("done"));
        }), [], maxTurns: 2);

        for (var i = 0; i < 4; i++)
            await Drain(session.StreamAsync($"question {i}", TestContext.Current.CancellationToken));

        Assert.Equal(2, session.History.Count(m => m.Role == ChatRole.User));
        var calls = session.History.SelectMany(m => m.Contents).OfType<FunctionCallContent>().Select(c => c.CallId);
        var results = session.History.SelectMany(m => m.Contents).OfType<FunctionResultContent>().Select(c => c.CallId);
        Assert.Equal(calls.Order(), results.Order());
    }

    [Fact]
    public async Task Failed_turn_is_dropped_from_history()
    {
        var fail = false;
        var session = new DriverChatSession(new FakeChatClient(_ => fail ? Faulting() : Stream(Text("ok"))), []);
        await Drain(session.StreamAsync("first", TestContext.Current.CancellationToken));
        var before = session.History.Count;

        fail = true;
        await Assert.ThrowsAsync<HttpRequestException>(() => Drain(session.StreamAsync("second", TestContext.Current.CancellationToken)));

        Assert.Equal(before, session.History.Count);
    }

    [Fact]
    public async Task Abandoned_turn_is_dropped_from_history()
    {
        var session = new DriverChatSession(new FakeChatClient(_ => Stream(Text("a"), Text("b"))), []);

        await foreach (var _ in session.StreamAsync("hi", TestContext.Current.CancellationToken))
            break;

        Assert.Single(session.History);
    }

    private static ChatResponseUpdate Text(string text) => new(ChatRole.Assistant, text);

    private static async Task Drain(IAsyncEnumerable<ChatResponseUpdate> updates)
    {
        await foreach (var _ in updates) { }
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Stream(params ChatResponseUpdate[] updates)
    {
        foreach (var update in updates)
        {
            yield return update;
            await Task.Yield();
        }
    }

    private static async IAsyncEnumerable<ChatResponseUpdate> Faulting()
    {
        yield return new ChatResponseUpdate(ChatRole.Assistant, [new FunctionCallContent("c1", "get_deliveries")]);
        await Task.Yield();
        throw new HttpRequestException("boom");
    }

    private sealed class FakeChatClient(Func<IList<ChatMessage>, IAsyncEnumerable<ChatResponseUpdate>> stream) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            stream(messages.ToList());

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
}
