namespace Void.Api.Mcp.Errors;

/// <summary>
/// Structured error metadata produced by an <see cref="IMcpExceptionMapper"/>.
/// </summary>
public sealed record McpErrorDescriptor(
    string ErrorCode,
    string Message,
    object? Errors = null,
    string? NextStep = null,
    bool ShouldLogError = false);
