using FluentValidation;
using ModelContextProtocol;
using Void.Core.Exceptions;

namespace Void.Api.Mcp.Errors;

/// <summary>
/// Framework-level fallback provider covering universal protocol/auth/validation codes and base exception categories.
/// Feature-specific error codes belong in dedicated <see cref="IMcpNextStepProvider"/> implementations.
/// </summary>
public sealed class DefaultMcpNextStepProvider : IMcpNextStepProvider
{
    public int Order => int.MaxValue;

    public string? Resolve(McpErrorContext context) => ResolveDefault(context);

    public static string ResolveDefault(McpErrorContext context)
    {
        if (!string.IsNullOrWhiteSpace(context.ErrorCode))
        {
            var byCode = context.ErrorCode.ToUpperInvariant() switch
            {
                "RBAC_FORBIDDEN" => "The caller lacks RBAC permission for this MCP tool; inform the user and do not retry.",
                "AUTH_REQUIRED" => "Authentication is missing or expired; ask the user to reconnect with a valid token or API key.",
                "VALIDATION_FAILED" => "Fix the invalid argument(s) listed in errors, then call the tool again.",
                _ => null
            };

            if (byCode is not null)
                return byCode;
        }

        return context.Exception switch
        {
            ValidationException => "Fix the invalid argument(s) listed in errors, then call the tool again.",
            NotFoundException => "Verify the target UUID using the corresponding list or tree tool, then call again.",
            ForbiddenException => "This action is forbidden for the current caller or protected resource; inform the user and do not retry.",
            AuthenticationException => "Authentication failed; ask the user to check credentials or reconnect.",
            ConflictException => "The request conflicts with existing data or state; re-read current state before retrying.",
            McpException => "Check the tool parameters against its schema and call again.",
            BusinessException => "Review the error message and adjust the inputs or inform the user before retrying.",
            _ => "An unexpected server error occurred; do not retry blindly, inform the user."
        };
    }
}
