namespace Void.Core.Services.Security;

/// <summary>
/// Evaluates whether an authenticated account is authorized to invoke a protected endpoint.
/// Implemented locally by <see cref="SecurityService"/> in AuthMode=Local (RBAC Center)
/// and remotely with snapshot caching by <see cref="RemoteSecurityService"/> in AuthMode=Remote (RBAC Client).
/// </summary>
public interface IEndpointAuthorizationService
{
    Task<bool> VerifyPermissionEndpointAsync(
        Guid accountId,
        string? routeTemplate,
        string requestPath,
        string method,
        CancellationToken cancellationToken = default);
}
