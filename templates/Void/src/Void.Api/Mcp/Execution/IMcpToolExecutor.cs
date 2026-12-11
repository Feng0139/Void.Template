using Mediator;
using ModelContextProtocol.Protocol;
using Void.Message.Responses;

namespace Void.Api.Mcp.Execution;

/// <summary>
/// Scoped helper injected into MCP tools to dispatch Mediator commands/queries and translate
/// responses and exceptions through the configured MCP error and serialization pipeline.
/// </summary>
public interface IMcpToolExecutor
{
    Task<CallToolResult> ExecuteAsync(
        Func<IMediator, CancellationToken, ValueTask<VoidResponse>> action,
        string toolName,
        CancellationToken cancellationToken = default);

    Task<CallToolResult> ExecuteAsync<T>(
        Func<IMediator, CancellationToken, ValueTask<VoidResponse<T>>> action,
        string toolName,
        CancellationToken cancellationToken = default);
}
