using System.Security.Claims;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
//#if (IncludeRBAC)
using Void.Api.Mcp.Authorization;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
//#endif
using Void.Api.Mcp.Middlewares;

namespace Void.Api.Mcp;

/// <summary>
/// Thin MCP request filter adapters delegating <c>tools/list</c> authorization to registered
/// principal authorizer strategies and <c>tools/call</c> execution to the ordered
/// <see cref="IMcpToolCallMiddleware"/> pipeline.
/// </summary>
public static class McpToolFilters
{
//#if (IncludeRBAC)
    private static readonly IMcpPrincipalAuthorizer[] FallbackAuthorizers =
    [
        new SystemApiKeyMcpAuthorizer(),
        new UserAccountMcpAuthorizer()
    ];

//#endif
    private static readonly IMcpToolCallMiddleware[] FallbackMiddlewares =
    [
        new ExceptionHandlingMcpCallMiddleware(),
//#if (IncludeRBAC)
        new RbacMcpCallMiddleware(),
//#endif
        new TruncationMcpCallMiddleware()
    ];

//#if (IncludeRBAC)
    public static McpRequestHandler<ListToolsRequestParams, ListToolsResult> FilterListTools(
        McpRequestHandler<ListToolsRequestParams, ListToolsResult> next)
    {
        return async (context, cancellationToken) =>
        {
            var result = await next(context, cancellationToken);
            if (result.Tools is null || result.Tools.Count == 0)
                return result;

            var authorizationService = context.Services?.GetService<IEndpointAuthorizationService>();
            if (authorizationService is null)
                return result;

            var registeredTools = ResolveRegisteredTools(context);
            var exemptNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var candidates = new List<EndpointAccessItem>();
            var endpointByToolName = new Dictionary<string, EndpointAccessItem>(StringComparer.OrdinalIgnoreCase);

            foreach (var protocolTool in result.Tools)
            {
                if (registeredTools.TryGetValue(protocolTool.Name, out var serverTool)
                    && McpToolEndpointDiscovery.IsPermissionCheckExempt(serverTool))
                {
                    exemptNames.Add(protocolTool.Name);
                    continue;
                }

                var endpointItem = new EndpointAccessItem(
                    McpConstants.BuildToolEndpoint(protocolTool.Name),
                    McpConstants.RbacMethod);

                candidates.Add(endpointItem);
                endpointByToolName[protocolTool.Name] = endpointItem;
            }

            if (candidates.Count == 0)
                return result;

            var principal = ResolvePrincipal(context);
            var authorized = await GetAuthorizedEndpointsAsync(
                principal, authorizationService, context.Services, candidates, cancellationToken);

            result.Tools = result.Tools
                .Where(tool =>
                    exemptNames.Contains(tool.Name)
                    || (endpointByToolName.TryGetValue(tool.Name, out var endpoint)
                        && authorized.Contains(endpoint)))
                .ToList();

            return result;
        };
    }

//#endif
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> FilterCallTool(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next)
    {
        return (context, cancellationToken) =>
        {
            var toolName = context.Params?.Name;
            var callContext = new McpToolCallContext
            {
                Request = context,
                ToolName = toolName,
                MatchedTool = string.IsNullOrWhiteSpace(toolName) ? null : ResolveMatchedTool(context, toolName),
                Principal = ResolvePrincipal(context)
            };

            var middlewares = ResolveMiddlewares(context.Services);

            Func<CancellationToken, ValueTask<CallToolResult>> pipeline = ct => next(context, ct);
            for (var i = middlewares.Length - 1; i >= 0; i--)
            {
                var middleware = middlewares[i];
                var nextDelegate = pipeline;
                pipeline = ct => middleware.InvokeAsync(callContext, nextDelegate, ct);
            }

            return pipeline(cancellationToken);
        };
    }

//#if (IncludeRBAC)
    internal static async Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
        ClaimsPrincipal? principal,
        IEndpointAuthorizationService authorizationService,
        IServiceProvider? services,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return new HashSet<EndpointAccessItem>();

        var authorizer = ResolveAuthorizer(principal, services);
        if (authorizer is null)
            return new HashSet<EndpointAccessItem>();

        return await authorizer.GetAuthorizedEndpointsAsync(
            principal, authorizationService, candidates, cancellationToken);
    }

    internal static async Task<bool> VerifyToolAccessAsync(
        ClaimsPrincipal? principal,
        IEndpointAuthorizationService authorizationService,
        IServiceProvider? services,
        string toolName,
        CancellationToken cancellationToken)
    {
        if (principal?.Identity?.IsAuthenticated != true)
            return false;

        var authorizer = ResolveAuthorizer(principal, services);
        if (authorizer is null)
            return false;

        var endpoint = McpConstants.BuildToolEndpoint(toolName);
        return await authorizer.VerifyEndpointAsync(
            principal, authorizationService, endpoint, McpConstants.RbacMethod, cancellationToken);
    }

    private static IMcpPrincipalAuthorizer? ResolveAuthorizer(ClaimsPrincipal principal, IServiceProvider? services)
    {
        var registered = services?.GetServices<IMcpPrincipalAuthorizer>().ToArray();
        var candidates = registered is { Length: > 0 } ? registered : FallbackAuthorizers;

        return candidates
            .OrderBy(a => a.Order)
            .FirstOrDefault(a => a.CanHandle(principal));
    }

//#endif
    private static IMcpToolCallMiddleware[] ResolveMiddlewares(IServiceProvider? services)
    {
        var registered = services?.GetServices<IMcpToolCallMiddleware>().ToArray();
        var candidates = registered is { Length: > 0 } ? registered : FallbackMiddlewares;
        return candidates.OrderBy(m => m.Order).ToArray();
    }

    private static ClaimsPrincipal? ResolvePrincipal(MessageContext context)
    {
        if (context.User?.Identity?.IsAuthenticated == true)
            return context.User;

        return context.Services?.GetService<IHttpContextAccessor>()?.HttpContext?.User;
    }

    private static Dictionary<string, McpServerTool> ResolveRegisteredTools(MessageContext context)
    {
        var map = new Dictionary<string, McpServerTool>(StringComparer.OrdinalIgnoreCase);

        if (context.Server?.ServerOptions?.ToolCollection is { } collection)
        {
            foreach (var tool in collection)
                map[tool.ProtocolTool.Name] = tool;
        }

        if (map.Count == 0 && context.Services is not null)
        {
            foreach (var tool in context.Services.GetServices<McpServerTool>())
                map[tool.ProtocolTool.Name] = tool;
        }

        return map;
    }

    private static McpServerTool? ResolveMatchedTool(
        RequestContext<CallToolRequestParams> context, string toolName)
    {
        if (context.MatchedPrimitive is McpServerTool matched)
            return matched;

        var registered = ResolveRegisteredTools(context);
        return registered.TryGetValue(toolName, out var tool) ? tool : null;
    }
}
