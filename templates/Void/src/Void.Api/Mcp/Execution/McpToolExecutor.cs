using Mediator;
using Microsoft.Extensions.Localization;
using ModelContextProtocol.Protocol;
using Void.Api.Mcp.Errors;
using Void.Core.Resources;
using Void.Message.Responses;

namespace Void.Api.Mcp.Execution;

public sealed class McpToolExecutor(
    IMediator mediator,
    IStringLocalizer<ErrorMessages> localizer,
    IEnumerable<IMcpExceptionMapper> exceptionMappers,
    IMcpNextStepResolver nextSteps,
    McpJsonOptions jsonOptions,
    ILogger<McpToolExecutor> logger) : IMcpToolExecutor
{
    public Task<CallToolResult> ExecuteAsync(
        Func<IMediator, CancellationToken, ValueTask<VoidResponse>> action,
        string toolName,
        CancellationToken cancellationToken = default)
    {
        return McpToolResult.ExecuteAsync(
            () => action(mediator, cancellationToken).AsTask(),
            localizer,
            logger,
            toolName,
            exceptionMappers,
            nextSteps,
            jsonOptions.SerializerOptions,
            cancellationToken);
    }

    public Task<CallToolResult> ExecuteAsync<T>(
        Func<IMediator, CancellationToken, ValueTask<VoidResponse<T>>> action,
        string toolName,
        CancellationToken cancellationToken = default)
    {
        return McpToolResult.ExecuteAsync(
            () => action(mediator, cancellationToken).AsTask(),
            localizer,
            logger,
            toolName,
            exceptionMappers,
            nextSteps,
            jsonOptions.SerializerOptions,
            cancellationToken);
    }
}
