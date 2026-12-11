namespace Void.Api.Mcp;

public static class McpConstants
{
    public const string AuthorizationPolicy = "McpAccess";
    public const string RbacControllerName = "Mcp";
    public const string RbacMethod = "MCP";
    public const string ToolEndpointPrefix = "/mcp/tools/";

    public static string BuildToolEndpoint(string toolName)
    {
        var normalized = toolName.Trim().Trim('/').ToLowerInvariant();
        return $"{ToolEndpointPrefix}{normalized}";
    }
}
