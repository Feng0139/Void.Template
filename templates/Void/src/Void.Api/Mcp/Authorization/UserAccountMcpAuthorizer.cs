using System.Security.Claims;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;

namespace Void.Api.Mcp.Authorization;

/// <summary>
/// Authorizes callers authenticated as a user account (JWT or Personal API Key).
/// </summary>
public sealed class UserAccountMcpAuthorizer : IMcpPrincipalAuthorizer
{
    public int Order => 1000;

    public bool CanHandle(ClaimsPrincipal principal) => ResolveAccountId(principal) != Guid.Empty;

    public async Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
        ClaimsPrincipal principal,
        IEndpointAuthorizationService authorizationService,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken)
    {
        var accountId = ResolveAccountId(principal);
        if (accountId == Guid.Empty)
            return new HashSet<EndpointAccessItem>();

        return await authorizationService.GetAuthorizedEndpointsAsync(
            accountId, candidates, cancellationToken);
    }

    public async Task<bool> VerifyEndpointAsync(
        ClaimsPrincipal principal,
        IEndpointAuthorizationService authorizationService,
        string endpoint,
        string method,
        CancellationToken cancellationToken)
    {
        var accountId = ResolveAccountId(principal);
        if (accountId == Guid.Empty)
            return false;

        return await authorizationService.VerifyPermissionEndpointAsync(
            accountId, endpoint, endpoint, method, cancellationToken);
    }

    private static Guid ResolveAccountId(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier)
                  ?? principal.FindFirstValue("sub");
        return Guid.TryParse(raw, out var accountId) ? accountId : Guid.Empty;
    }
}
