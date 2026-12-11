namespace Void.Api.Mcp.Errors;

/// <summary>
/// Extension point for feature modules to supply domain-specific <c>nextStep</c> guidance for MCP errors
/// without modifying core MCP infrastructure.
/// </summary>
public interface IMcpNextStepProvider
{
    /// <summary>Execution priority; lower values run first. Core fallback runs at <see cref="int.MaxValue"/>.</summary>
    int Order => 0;

    /// <summary>Returns an actionable next-step hint for the error, or <see langword="null"/> to defer.</summary>
    string? Resolve(McpErrorContext context);
}
