using Microsoft.Extensions.Localization;
using Void.Core.Resources;

namespace Void.Api.Mcp.Errors;

/// <summary>
/// Extension point to map custom exception types into MCP error payloads without modifying <see cref="McpToolResult"/>.
/// </summary>
public interface IMcpExceptionMapper
{
    /// <summary>Matching priority; lower values run first. Default fallback runs at <see cref="int.MaxValue"/>.</summary>
    int Order => 0;

    /// <summary>Returns an error descriptor for <paramref name="exception"/>, or <see langword="null"/> to defer.</summary>
    McpErrorDescriptor? Map(Exception exception, IStringLocalizer<ErrorMessages>? localizer);
}
