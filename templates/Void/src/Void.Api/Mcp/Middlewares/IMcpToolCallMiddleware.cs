using ModelContextProtocol.Protocol;

namespace Void.Api.Mcp.Middlewares;

/// <summary>
/// Ordered onion-style middleware for MCP <c>tools/call</c> requests.
/// </summary>
public interface IMcpToolCallMiddleware
{
    /// <summary>Outer-to-inner priority; lower values execute first on entry and last on exit.</summary>
    int Order => 0;

    ValueTask<CallToolResult> InvokeAsync(
        McpToolCallContext context,
        Func<CancellationToken, ValueTask<CallToolResult>> next,
        CancellationToken cancellationToken);
}
