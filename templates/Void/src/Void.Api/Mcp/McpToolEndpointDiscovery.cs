using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Server;
using Void.Message.Attributes;
using Void.Message.Dto.Security;

namespace Void.Api.Mcp;

/// <summary>
/// Discovers RBAC-protected MCP tools registered in DI and maps them into virtual
/// <see cref="ServiceEndpointItem"/> entries (<c>MCP /mcp/tools/{tool_name}</c>).
/// Tools decorated with <see cref="IAllowAnonymous"/> or <see cref="SkipPermissionCheckAttribute"/>
/// are excluded from RBAC endpoint registration.
/// </summary>
public static class McpToolEndpointDiscovery
{
    public static IReadOnlyList<ServiceEndpointItem> DiscoverToolEndpoints(IEnumerable<McpServerTool> tools)
    {
        var endpoints = new List<ServiceEndpointItem>();

        foreach (var tool in tools)
        {
            if (IsPermissionCheckExempt(tool))
                continue;

            var name = tool.ProtocolTool.Name;
            if (string.IsNullOrWhiteSpace(name))
                continue;

            var description = string.IsNullOrWhiteSpace(tool.ProtocolTool.Description)
                ? $"Mcp.{name}"
                : tool.ProtocolTool.Description.Trim();

            endpoints.Add(new ServiceEndpointItem(
                McpConstants.RbacControllerName,
                McpConstants.BuildToolEndpoint(name),
                McpConstants.RbacMethod,
                description));
        }

        return endpoints
            .DistinctBy(item => (item.Endpoint, item.Method))
            .OrderBy(item => item.Endpoint, StringComparer.Ordinal)
            .ToArray();
    }

    internal static bool IsPermissionCheckExempt(McpServerTool tool)
    {
        return tool.Metadata.OfType<IAllowAnonymous>().Any()
               || tool.Metadata.OfType<SkipPermissionCheckAttribute>().Any();
    }
}
