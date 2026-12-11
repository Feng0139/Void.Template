namespace Void.Api.Mcp.Errors;

/// <summary>
/// Resolves an actionable <c>nextStep</c> hint by consulting registered <see cref="IMcpNextStepProvider"/> instances in order.
/// </summary>
public interface IMcpNextStepResolver
{
    string Resolve(McpErrorContext context);
}
