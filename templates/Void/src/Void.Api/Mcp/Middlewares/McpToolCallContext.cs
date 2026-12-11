using System.Security.Claims;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace Void.Api.Mcp.Middlewares;

/// <summary>
/// Context passed through the <see cref="IMcpToolCallMiddleware"/> pipeline during an MCP <c>tools/call</c> request.
/// </summary>
public sealed class McpToolCallContext
{
    public required RequestContext<CallToolRequestParams> Request { get; init; }
    public string? ToolName { get; init; }
    public McpServerTool? MatchedTool { get; init; }
    public ClaimsPrincipal? Principal { get; init; }
    public IServiceProvider? Services => Request.Services;
}
