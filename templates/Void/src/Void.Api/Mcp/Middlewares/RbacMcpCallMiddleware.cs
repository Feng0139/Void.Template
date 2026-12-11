using Microsoft.Extensions.Localization;
using ModelContextProtocol.Protocol;
using Void.Api.Mcp.Authorization;
using Void.Api.Mcp.Errors;
using Void.Core.Extensions;
using Void.Core.Resources;
using Void.Core.Services.Security;

namespace Void.Api.Mcp.Middlewares;

/// <summary>
/// Enforces per-tool RBAC (<c>MCP /mcp/tools/{tool_name}</c>) via registered <see cref="IMcpPrincipalAuthorizer"/> strategies.
/// </summary>
public sealed class RbacMcpCallMiddleware : IMcpToolCallMiddleware
{
    public int Order => McpMiddlewareOrders.Rbac;

    public async ValueTask<CallToolResult> InvokeAsync(
        McpToolCallContext context,
        Func<CancellationToken, ValueTask<CallToolResult>> next,
        CancellationToken cancellationToken)
    {
        var toolName = context.ToolName;
        if (!string.IsNullOrWhiteSpace(toolName)
            && (context.MatchedTool is null || !McpToolEndpointDiscovery.IsPermissionCheckExempt(context.MatchedTool)))
        {
            var services = context.Services;
            var authorizationService = services?.GetService<IEndpointAuthorizationService>();
            if (authorizationService is not null)
            {
                var allowed = await McpToolFilters.VerifyToolAccessAsync(
                    context.Principal,
                    authorizationService,
                    services,
                    toolName,
                    cancellationToken);

                if (!allowed)
                {
                    var localizer = services?.GetService<IStringLocalizer<ErrorMessages>>();
                    var nextSteps = services?.GetService<IMcpNextStepResolver>();
                    var jsonOptions = services?.GetService<McpJsonOptions>()?.SerializerOptions;
                    var message = localizer?.GetError("RBAC_FORBIDDEN") ?? "Forbidden";

                    return McpToolResult.Error(
                        "RBAC_FORBIDDEN",
                        message,
                        nextSteps: nextSteps,
                        toolName: toolName,
                        jsonOptions: jsonOptions);
                }
            }
        }

        return await next(cancellationToken);
    }
}
