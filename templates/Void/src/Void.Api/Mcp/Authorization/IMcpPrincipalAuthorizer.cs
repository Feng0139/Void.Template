using System.Security.Claims;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;

namespace Void.Api.Mcp.Authorization;

/// <summary>
/// Strategy for authorizing a specific caller <see cref="ClaimsPrincipal"/> kind (e.g. user JWT/API key,
/// system API key, OAuth client credentials) against RBAC-protected MCP tool endpoints.
/// </summary>
public interface IMcpPrincipalAuthorizer
{
    /// <summary>Matching priority; lower values are evaluated first.</summary>
    int Order => 0;

    bool CanHandle(ClaimsPrincipal principal);

    Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
        ClaimsPrincipal principal,
        IEndpointAuthorizationService authorizationService,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken);

    Task<bool> VerifyEndpointAsync(
        ClaimsPrincipal principal,
        IEndpointAuthorizationService authorizationService,
        string endpoint,
        string method,
        CancellationToken cancellationToken);
}
