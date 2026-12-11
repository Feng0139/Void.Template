using Microsoft.Extensions.Localization;
using ModelContextProtocol.Protocol;
using Void.Api.Mcp.Errors;
using Void.Core.Resources;

namespace Void.Api.Mcp.Middlewares;

/// <summary>
/// Outermost built-in call middleware that translates uncaught exceptions through
/// registered <see cref="IMcpExceptionMapper"/> and <see cref="IMcpNextStepResolver"/> services.
/// </summary>
public sealed class ExceptionHandlingMcpCallMiddleware : IMcpToolCallMiddleware
{
    public int Order => McpMiddlewareOrders.ExceptionHandling;

    public async ValueTask<CallToolResult> InvokeAsync(
        McpToolCallContext context,
        Func<CancellationToken, ValueTask<CallToolResult>> next,
        CancellationToken cancellationToken)
    {
        try
        {
            return await next(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var services = context.Services;
            var localizer = services?.GetService<IStringLocalizer<ErrorMessages>>();
            var logger = services?.GetService<ILoggerFactory>()?.CreateLogger("Void.Api.Mcp");
            var mappers = services?.GetServices<IMcpExceptionMapper>();
            var nextSteps = services?.GetService<IMcpNextStepResolver>();
            var jsonOptions = services?.GetService<McpJsonOptions>()?.SerializerOptions;

            return McpToolResult.FromException(
                ex,
                localizer,
                logger,
                context.ToolName,
                mappers,
                nextSteps,
                jsonOptions);
        }
    }
}
