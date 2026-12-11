namespace Void.Api.Mcp.Errors;

public sealed class McpNextStepResolver(IEnumerable<IMcpNextStepProvider> providers) : IMcpNextStepResolver
{
    private readonly IMcpNextStepProvider[] _ordered = providers.OrderBy(p => p.Order).ToArray();

    public string Resolve(McpErrorContext context)
    {
        foreach (var provider in _ordered)
        {
            var nextStep = provider.Resolve(context);
            if (!string.IsNullOrWhiteSpace(nextStep))
                return nextStep;
        }

        return DefaultMcpNextStepProvider.ResolveDefault(context);
    }
}
