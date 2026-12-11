using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.Options;
//#if (IncludeMcp)
using ModelContextProtocol.Server;
using Void.Api.Mcp;
//#endif
using Void.Core.Options;
using Void.Core.Services.Security;
using Void.Message.Attributes;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;

namespace Void.Api.HostedServices;

/// <summary>
/// Discovers all protected controller endpoints in this service at startup and persists them
/// to <see cref="IEndpointService"/> under the configured <see cref="SecurityOptions.ServiceName"/>.
/// </summary>
public sealed class EndpointInitializationHostedService(
    IActionDescriptorCollectionProvider actionDescriptorProvider,
    IServiceScopeFactory serviceScopeFactory,
    IOptions<SecurityOptions> securityOptions,
    IOptions<HangfireOptions> hangfireOptions,
//#if (IncludeMcp)
    IEnumerable<McpServerTool> mcpTools,
//#endif
    ILogger<EndpointInitializationHostedService> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var endpoints = DiscoverEndpoints(
            actionDescriptorProvider,
            hangfireOptions.Value
//#if (IncludeMcp)
            , mcpTools
//#endif
            );
        var serviceName = SecurityEndpointNormalizer.NormalizeServiceName(securityOptions.Value.ServiceName);

        try
        {
            using var scope = serviceScopeFactory.CreateScope();
            var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
            await mediator.Send(new RegisterServiceEndpointsCommand(serviceName, endpoints), cancellationToken);
            logger.LogInformation(
                "Registered {Count} protected RBAC endpoints for service '{ServiceName}'.",
                endpoints.Count,
                serviceName);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to persist discovered RBAC endpoints for service '{ServiceName}'.",
                serviceName);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    internal static IReadOnlyList<ServiceEndpointItem> DiscoverEndpoints(
        IActionDescriptorCollectionProvider actionDescriptorProvider,
        HangfireOptions? hangfireOptions = null
//#if (IncludeMcp)
        , IEnumerable<McpServerTool>? mcpTools = null
//#endif
        )
    {
        var endpoints = new List<ServiceEndpointItem>();

        foreach (var descriptor in actionDescriptorProvider.ActionDescriptors.Items.OfType<ControllerActionDescriptor>())
        {
            var metadata = descriptor.EndpointMetadata;
            if (metadata.OfType<IAllowAnonymous>().Any() || metadata.OfType<SkipPermissionCheckAttribute>().Any())
                continue;

            var template = descriptor.AttributeRouteInfo?.Template;
            if (string.IsNullOrWhiteSpace(template))
                continue;

            var normalizedEndpoint = SecurityEndpointNormalizer.NormalizeEndpoint(template);
            var methods = metadata
                .OfType<HttpMethodMetadata>()
                .SelectMany(item => item.HttpMethods)
                .Select(SecurityEndpointNormalizer.NormalizeMethod)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            foreach (var method in methods)
            {
                endpoints.Add(new ServiceEndpointItem(
                    descriptor.ControllerName,
                    normalizedEndpoint,
                    method,
                    $"{descriptor.ControllerName}.{descriptor.ActionName}"));
            }
        }

        if (hangfireOptions is { Enable: true, Dashboard.Enable: true })
        {
            var dashboardEndpoint = SecurityEndpointNormalizer.NormalizeEndpoint(hangfireOptions.Dashboard.Path);
            endpoints.Add(new ServiceEndpointItem("Hangfire", dashboardEndpoint, "GET", "Hangfire.Dashboard.Read"));
            endpoints.Add(new ServiceEndpointItem("Hangfire", dashboardEndpoint, "POST", "Hangfire.Dashboard.Write"));
        }

//#if (IncludeMcp)
        if (mcpTools is not null)
            endpoints.AddRange(McpToolEndpointDiscovery.DiscoverToolEndpoints(mcpTools));
//#endif

        return endpoints
            .DistinctBy(item => (item.Endpoint, item.Method))
            .OrderBy(item => item.Controller, StringComparer.Ordinal)
            .ThenBy(item => item.Endpoint, StringComparer.Ordinal)
            .ThenBy(item => item.Method, StringComparer.Ordinal)
            .ToArray();
    }
}
