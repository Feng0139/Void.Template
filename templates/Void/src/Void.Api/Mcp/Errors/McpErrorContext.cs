namespace Void.Api.Mcp.Errors;

/// <summary>
/// Context passed to <see cref="IMcpNextStepProvider"/> implementations when building an MCP error's <c>nextStep</c>.
/// </summary>
public sealed record McpErrorContext(string? ErrorCode, Exception? Exception = null, string? ToolName = null);
