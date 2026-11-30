using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using OllamaSharp;

namespace DriverAgent;

/// <summary>A tool call the model made, reported before the tool runs.</summary>
public sealed record ToolInvocation(string Name, IReadOnlyDictionary<string, object?> Arguments);

public static class DriverChatClientFactory
{
    /// <param name="onToolInvoked">Called before each tool runs.</param>
    /// <param name="configure">Hook to add host-specific middleware after the standard pipeline.</param>
    public static IChatClient Create(
        DriverAgentOptions options,
        Action<ToolInvocation>? onToolInvoked = null,
        Action<ChatClientBuilder>? configure = null)
    {
        var builder = new ChatClientBuilder(new OllamaApiClient(new Uri(options.OllamaUrl), options.Model))
            .UseFunctionInvocation(configure: c =>
            {
                c.FunctionInvoker = async (context, ct) =>
                {
                    onToolInvoked?.Invoke(new ToolInvocation(
                        context.Function.Name,
                        context.Arguments.ToDictionary(a => a.Key, a => a.Value)));
                    return await context.Function.InvokeAsync(context.Arguments, ct);
                };
            })
            .UseDistributedCache(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

        configure?.Invoke(builder);
        return builder.Build();
    }
}
