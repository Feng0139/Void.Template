using System.ComponentModel;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Void.Core.Options;
using Void.Core.Services.Identity;
//#if (IncludeRBAC)
using Void.Message.Attributes;
//#endif

namespace Void.Api.Mcp.Tools;

/// <summary>
/// Built-in read-only MCP diagnostic tools. Business tools should be added in feature-specific
/// <c>[McpServerToolType]</c> classes that dispatch Commands/Queries via <c>IMediator</c>.
/// </summary>
[McpServerToolType]
public sealed class SystemMcpTools
{
    [McpServerTool(Name = "get_current_identity", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Returns the authenticated caller identity (user account or system API key) and MCP server metadata.")]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public CallToolResult GetCurrentIdentity(
        ICurrentUser currentUser,
        IHttpContextAccessor httpContextAccessor,
        IOptions<McpOptions> mcpOptions,
        McpJsonOptions jsonOptions)
    {
        var principal = httpContextAccessor.HttpContext?.User;
        var apiKeyKind = principal?.FindFirstValue("api_key_kind");
        var apiKeyId = principal?.FindFirstValue("api_key_id");

        return McpToolResult.Ok(new
        {
            service = mcpOptions.Value.ServerName,
            version = mcpOptions.Value.ServerVersion,
            isAuthenticated = currentUser.IsAuthenticated,
            accountId = currentUser.Id,
            userName = currentUser.UserName,
            authType = string.IsNullOrEmpty(apiKeyKind) ? "Jwt" : $"{apiKeyKind}ApiKey",
            apiKeyId = Guid.TryParse(apiKeyId, out var parsedKeyId) ? parsedKeyId : (Guid?)null
        }, jsonOptions.SerializerOptions);
    }
}
