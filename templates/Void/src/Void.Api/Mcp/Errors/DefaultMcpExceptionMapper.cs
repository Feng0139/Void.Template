using FluentValidation;
using Microsoft.Extensions.Localization;
using ModelContextProtocol;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Resources;

namespace Void.Api.Mcp.Errors;

/// <summary>
/// Framework-level fallback exception mapper for FluentValidation, <see cref="BusinessException"/>,
/// <see cref="McpException"/>, and unexpected failures.
/// </summary>
public sealed class DefaultMcpExceptionMapper : IMcpExceptionMapper
{
    public int Order => int.MaxValue;

    public McpErrorDescriptor? Map(Exception exception, IStringLocalizer<ErrorMessages>? localizer)
        => MapDefault(exception, localizer);

    public static McpErrorDescriptor MapDefault(Exception exception, IStringLocalizer<ErrorMessages>? localizer)
    {
        return exception switch
        {
            ValidationException validationException => new McpErrorDescriptor(
                "VALIDATION_FAILED",
                localizer?.GetError("VALIDATION_FAILED") ?? "Validation failed",
                validationException.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Select(e => e.ErrorMessage).Distinct().ToArray())),

            BusinessException businessException => new McpErrorDescriptor(
                businessException.ErrorCode ?? "BUSINESS_ERROR",
                businessException.Message),

            McpException mcpException => new McpErrorDescriptor(
                "MCP_ERROR",
                mcpException.Message),

            _ => new McpErrorDescriptor(
                "INTERNAL_SERVER_ERROR",
                localizer?.GetError("INTERNAL_SERVER_ERROR") ?? "Internal server error",
                ShouldLogError: true)
        };
    }
}
