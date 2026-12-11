using Void.Message.Dto.Security;

namespace Void.Core.Services.Security;

/// <summary>
/// Evaluates whether an authenticated account or system API key is authorized to invoke
/// protected endpoints. Implemented locally by <see cref="SecurityService"/> in AuthMode=Local
/// (RBAC Center) and remotely with snapshot caching by <see cref="RemoteSecurityService"/> in
/// AuthMode=Remote (RBAC Client).
/// </summary>
public interface IEndpointAuthorizationService
{
    Task<bool> VerifyPermissionEndpointAsync(
        Guid accountId,
        string? routeTemplate,
        string requestPath,
        string method,
        CancellationToken cancellationToken = default);

    Task<bool> VerifySystemApiKeyEndpointAsync(
        Guid systemApiKeyId,
        string? routeTemplate,
        string requestPath,
        string method,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedEndpointsAsync(
        Guid accountId,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken = default);

    Task<IReadOnlySet<EndpointAccessItem>> GetAuthorizedSystemApiKeyEndpointsAsync(
        Guid systemApiKeyId,
        IReadOnlyCollection<EndpointAccessItem> candidates,
        CancellationToken cancellationToken = default);
}
