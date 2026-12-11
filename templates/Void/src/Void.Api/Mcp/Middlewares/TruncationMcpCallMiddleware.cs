using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using Void.Core.Options;

namespace Void.Api.Mcp.Middlewares;

/// <summary>
/// Truncates oversized successful tool responses safely according to <see cref="McpOptions.MaxResultChars"/>.
/// </summary>
public sealed class TruncationMcpCallMiddleware : IMcpToolCallMiddleware
{
    public int Order => McpMiddlewareOrders.Truncation;

    public async ValueTask<CallToolResult> InvokeAsync(
        McpToolCallContext context,
        Func<CancellationToken, ValueTask<CallToolResult>> next,
        CancellationToken cancellationToken)
    {
        var result = await next(cancellationToken);
        var services = context.Services;
        var maxResultChars = services?.GetService<IOptions<McpOptions>>()?.Value.MaxResultChars
                             ?? McpToolResult.DefaultMaxResultChars;
        var jsonOptions = services?.GetService<McpJsonOptions>()?.SerializerOptions;

        return McpToolResult.ApplyTruncation(result, maxResultChars, jsonOptions);
    }
}
