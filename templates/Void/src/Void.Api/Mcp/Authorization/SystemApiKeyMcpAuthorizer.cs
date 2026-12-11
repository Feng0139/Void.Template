using System.Security.Claims;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;

namespace Void.Api.Mcp.Authorization;

/// <summary>
/// Authorizes callers authenticated via a System API Key (<c>api_key_kind = System</c>).
/// </summary>
public sealed class SystemApiKeyMcpAuthorizer : IMcpPrincipalAuthorizer
{
    public int Order => 100;

    public bool CanHandle(ClaimsPrincipal principal)
        => string.Equals(principal.FindFirstValue("api_key_kind"), "System", StringComparison.Ordinal);

    public async Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
        ClaimsPrincipal principal,
        IEndpointAuthorizationService authorizationService,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken)
    {
        var keyId = ResolveSystemApiKeyId(principal);
        if (keyId == Guid.Empty)
            return new HashSet<EndpointAccessItem>();

        return await authorizationService.GetAuthorizedSystemApiKeyEndpointsAsync(
            keyId, candidates, cancellationToken);
    }

    public async Task<bool> VerifyEndpointAsync(
        ClaimsPrincipal principal,
        IEndpointAuthorizationService authorizationService,
        string endpoint,
        string method,
        CancellationToken cancellationToken)
    {
        var keyId = ResolveSystemApiKeyId(principal);
        if (keyId == Guid.Empty)
            return false;

        return await authorizationService.VerifySystemApiKeyEndpointAsync(
            keyId, endpoint, endpoint, method, cancellationToken);
    }

    private static Guid ResolveSystemApiKeyId(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue("api_key_id");
        return Guid.TryParse(raw, out var keyId) ? keyId : Guid.Empty;
    }
}
