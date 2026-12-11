namespace Void.Api.Mcp.Middlewares;

/// <summary>
/// Well-known <see cref="IMcpToolCallMiddleware.Order"/> slots for built-in MCP call middlewares.
/// </summary>
public static class McpMiddlewareOrders
{
    public const int ExceptionHandling = 100;
//#if (IncludeRBAC)
    public const int Rbac = 200;
//#endif
    public const int Truncation = 300;
}
