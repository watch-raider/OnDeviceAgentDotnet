using Microsoft.Extensions.AI;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace DriverAgent;

/// <summary>A tool call the model made, reported before the tool runs.</summary>
public sealed record ToolInvocation(string Name, IReadOnlyDictionary<string, object?> Arguments);

public static class DriverChatClientFactory
{
    /// <summary>Wraps a model client in the standard pipeline: function invocation and caching.</summary>
    /// <param name="onToolInvoked">Called before each tool runs.</param>
    /// <param name="onAuthenticationFailed">
    /// Called when a tool is rejected for authentication. The tool loop is stopped, because
    /// <see cref="FunctionInvokingChatClient"/> would otherwise hide the exception from the caller.
    /// </param>
    /// <param name="configure">Hook to add host-specific middleware after the standard pipeline.</param>
    public static IChatClient Create(
        IChatClient model,
        Action<ToolInvocation>? onToolInvoked = null,
        Action<DriverAuthenticationException>? onAuthenticationFailed = null,
        Action<ChatClientBuilder>? configure = null)
    {
        var builder = new ChatClientBuilder(model)
            .UseFunctionInvocation(configure: c =>
            {
                c.FunctionInvoker = async (context, ct) =>
                {
                    onToolInvoked?.Invoke(new ToolInvocation(
                        context.Function.Name,
                        context.Arguments.ToDictionary(a => a.Key, a => a.Value)));
                    try
                    {
                        return await context.Function.InvokeAsync(context.Arguments, ct);
                    }
                    catch (DriverAuthenticationException ex)
                    {
                        onAuthenticationFailed?.Invoke(ex);
                        context.Terminate = true;
                        return "Not signed in.";
                    }
                };
            })
            .UseDistributedCache(new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));

        configure?.Invoke(builder);
        return builder.Build();
    }
}
