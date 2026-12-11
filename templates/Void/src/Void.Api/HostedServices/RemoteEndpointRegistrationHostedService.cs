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
using Void.Message.Dto.Security;

namespace Void.Api.HostedServices;

/// <summary>
/// Discovers all protected controller endpoints in this business service at startup
/// and registers them with the central Identity/RBAC service under <see cref="SecurityOptions.ServiceName"/>.
/// </summary>
public sealed class RemoteEndpointRegistrationHostedService(
    IActionDescriptorCollectionProvider actionDescriptorProvider,
    IRemoteSecurityClient remoteSecurityClient,
    IOptions<SecurityOptions> securityOptions,
    IOptions<HangfireOptions> hangfireOptions,
//#if (IncludeMcp)
    IEnumerable<McpServerTool> mcpTools,
//#endif
    ILogger<RemoteEndpointRegistrationHostedService> logger)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var options = securityOptions.Value;
        var serviceName = SecurityEndpointNormalizer.NormalizeServiceName(options.ServiceName);

        if (string.IsNullOrWhiteSpace(options.CenterBaseUrl) || string.IsNullOrWhiteSpace(options.CenterApiKey))
        {
            logger.LogWarning(
                "Skipping remote RBAC endpoint registration for service '{ServiceName}' because Security:CenterBaseUrl or Security:CenterApiKey is not configured.",
                serviceName);
            return;
        }

        var endpoints = DiscoverEndpoints(
            actionDescriptorProvider,
            hangfireOptions.Value
//#if (IncludeMcp)
            , mcpTools
//#endif
            );

        try
        {
            await remoteSecurityClient.RegisterEndpointsAsync(serviceName, endpoints, cancellationToken);
            logger.LogInformation(
                "Registered {Count} protected RBAC endpoints for service '{ServiceName}' with Identity Center.",
                endpoints.Count,
                serviceName);
        }
        catch (Exception ex)
        {
            logger.LogWarning(
                ex,
                "Failed to register RBAC endpoints for service '{ServiceName}' with Identity Center at '{CenterBaseUrl}'.",
                serviceName,
                options.CenterBaseUrl);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private static IReadOnlyList<ServiceEndpointItem> DiscoverEndpoints(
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
