using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Persistence.Entities.OAuthServer;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Enum.OAuthServer;

namespace Void.Core.Services.OAuth;

public interface IOAuthAppService
{
    Task<OAuthClientCreatedDto> CreateAsync(
        CreateOAuthClientCommand command, CancellationToken cancellationToken = default);

    Task<OAuthClientRegistrationResponse> RegisterDynamicAsync(
        RegisterDynamicOAuthClientCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<OAuthClientDto>> GetMineAsync(CancellationToken cancellationToken = default);

    Task<OAuthClientDto> GetMineByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<OAuthClientDto> UpdateMineAsync(
        UpdateOAuthClientCommand command, CancellationToken cancellationToken = default);

    Task<OAuthClientSecretDto> RotateMySecretAsync(
        RotateOAuthClientSecretCommand command, CancellationToken cancellationToken = default);

    Task DeleteMineAsync(DeleteOAuthClientCommand command, CancellationToken cancellationToken = default);

    Task<OAuthClient?> FindActiveByClientIdAsync(string clientId, CancellationToken cancellationToken = default);

    Task TouchLastUsedAsync(string clientId, CancellationToken cancellationToken = default);

    Task<int> CleanupStaleDynamicClientsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, string>> GetClientNamesAsync(
        IReadOnlyList<string> clientIds, CancellationToken cancellationToken = default);

    bool VerifySecret(OAuthClient client, string? clientSecret);
}

public sealed class OAuthAppService(
    IRepository<OAuthClient> clientRepository,
    IRepository<OAuthUserConsent> consentRepository,
    IRepository<OAuthRefreshToken> refreshTokenRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<OAuthOptions> options,
    IStringLocalizer<ErrorMessages> localizer)
    : IOAuthAppService, IScopedDependency
{
    public async Task<OAuthClientCreatedDto> CreateAsync(
        CreateOAuthClientCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var clientId = CreateClientId();
        string? plainSecret = null;
        string? secretHash = null;

        if (command.ClientType == OAuthClientType.Confidential)
        {
            plainSecret = CreateClientSecret();
            secretHash = HashSecret(plainSecret);
        }

        var entity = new OAuthClient
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            ClientSecretHash = secretHash,
            Name = command.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(command.Description) ? null : command.Description.Trim(),
            ClientType = command.ClientType,
            RedirectUris = NormalizeList(command.RedirectUris),
            AllowedGrantTypes = NormalizeList(command.AllowedGrantTypes),
            AllowedScopes = NormalizeList(command.AllowedScopes),
            RequirePkce = command.ClientType == OAuthClientType.Public || command.RequirePkce,
            RequireConsent = command.RequireConsent,
            IsActive = true,
            CreatedAt = timeProvider.GetUtcNow(),
            CreatedBy = accountId
        };

        await clientRepository.InsertAsync(entity, cancellationToken);

        return new OAuthClientCreatedDto(ToDto(entity), plainSecret);
    }

    public async Task<OAuthClientRegistrationResponse> RegisterDynamicAsync(
        RegisterDynamicOAuthClientCommand command, CancellationToken cancellationToken = default)
    {
        var serverOptions = options.Value.Server;
        var dcr = serverOptions.DynamicClientRegistration;
        if (!dcr.Enable)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.AccessDenied,
                "Dynamic client registration is disabled.",
                HttpStatusCode.Forbidden);
        }

        var grantTypes = command.GrantTypes is { Count: > 0 }
            ? NormalizeList(command.GrantTypes)
            : [OAuthServerConstants.GrantTypes.AuthorizationCode];

        if (grantTypes.Length == 0)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClientMetadata,
                "At least one grant_type is required.");
        }

        var allowedGrantTypes = dcr.GetEffectiveAllowedGrantTypes();
        foreach (var grant in grantTypes)
        {
            if (grant == OAuthServerConstants.GrantTypes.ClientCredentials
                || !OAuthServerConstants.GrantTypes.All.Contains(grant, StringComparer.Ordinal)
                || !allowedGrantTypes.Contains(grant, StringComparer.Ordinal))
            {
                throw new OAuthServerException(
                    OAuthServerConstants.Errors.InvalidClientMetadata,
                    $"Grant type '{grant}' is not allowed for dynamic client registration.");
            }
        }

        var requiresAuthCode = grantTypes.Contains(
            OAuthServerConstants.GrantTypes.AuthorizationCode, StringComparer.Ordinal);
        var responseTypes = command.ResponseTypes is { Count: > 0 }
            ? NormalizeList(command.ResponseTypes)
            : requiresAuthCode ? [OAuthServerConstants.ResponseTypes.Code] : [];

        if (responseTypes.Any(rt => rt != OAuthServerConstants.ResponseTypes.Code)
            || (requiresAuthCode && !responseTypes.Contains(OAuthServerConstants.ResponseTypes.Code, StringComparer.Ordinal)))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClientMetadata,
                "response_types must match the requested grant_types and only 'code' is supported.");
        }

        var allowedAuthMethods = dcr.GetEffectiveAllowedTokenEndpointAuthMethods();
        var authMethod = string.IsNullOrWhiteSpace(command.TokenEndpointAuthMethod)
            ? (allowedAuthMethods.Contains(
                OAuthServerConstants.TokenEndpointAuthMethods.ClientSecretBasic, StringComparer.Ordinal)
                ? OAuthServerConstants.TokenEndpointAuthMethods.ClientSecretBasic
                : OAuthServerConstants.TokenEndpointAuthMethods.None)
            : command.TokenEndpointAuthMethod.Trim();

        if (!OAuthServerConstants.TokenEndpointAuthMethods.All.Contains(authMethod, StringComparer.Ordinal)
            || !allowedAuthMethods.Contains(authMethod, StringComparer.Ordinal))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClientMetadata,
                $"token_endpoint_auth_method '{authMethod}' is not supported.");
        }

        var redirectUris = command.RedirectUris is { Count: > 0 }
            ? NormalizeList(command.RedirectUris)
            : [];

        if (requiresAuthCode && redirectUris.Length == 0)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidRedirectUri,
                "At least one redirect_uri is required for authorization_code grant.");
        }

        var maxRedirectUris = Math.Max(1, dcr.MaxRedirectUris);
        if (redirectUris.Length > maxRedirectUris)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidRedirectUri,
                $"At most {maxRedirectUris} redirect_uris are allowed.");
        }

        foreach (var uri in redirectUris)
        {
            if (!IsAllowedDynamicRedirectUri(uri, dcr))
            {
                throw new OAuthServerException(
                    OAuthServerConstants.Errors.InvalidRedirectUri,
                    $"Redirect URI '{uri}' is not valid or not allowed.");
            }
        }

        if (!string.IsNullOrWhiteSpace(command.ClientUri)
            && !IsAllowedMetadataWebUri(command.ClientUri.Trim(), dcr.AllowLoopbackRedirectUris))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClientMetadata,
                "client_uri must be a valid absolute http(s) URI without a fragment.");
        }

        if (!string.IsNullOrWhiteSpace(command.LogoUri)
            && !IsAllowedMetadataWebUri(command.LogoUri.Trim(), dcr.AllowLoopbackRedirectUris))
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClientMetadata,
                "logo_uri must be a valid absolute http(s) URI without a fragment.");
        }

        var allowedScopePool = dcr.GetEffectiveAllowedScopes(serverOptions);

        string[] grantedScopes;
        if (string.IsNullOrWhiteSpace(command.Scope))
        {
            grantedScopes = allowedScopePool;
        }
        else
        {
            grantedScopes = command.Scope
                .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            if (grantedScopes.Length == 0
                || grantedScopes.Any(scope => !allowedScopePool.Contains(scope, StringComparer.Ordinal)))
            {
                throw new OAuthServerException(
                    OAuthServerConstants.Errors.InvalidClientMetadata,
                    "One or more requested scopes are not allowed for dynamic client registration.");
            }
        }

        var clientName = string.IsNullOrWhiteSpace(command.ClientName)
            ? "Dynamic OAuth Client"
            : command.ClientName.Trim();

        if (clientName.Length > 100)
        {
            throw new OAuthServerException(
                OAuthServerConstants.Errors.InvalidClientMetadata,
                "client_name must not exceed 100 characters.");
        }

        var clientType = authMethod == OAuthServerConstants.TokenEndpointAuthMethods.None
            ? OAuthClientType.Public
            : OAuthClientType.Confidential;

        var clientId = CreateClientId("void_dcr_");
        string? plainSecret = null;
        string? secretHash = null;

        if (clientType == OAuthClientType.Confidential)
        {
            plainSecret = CreateClientSecret();
            secretHash = HashSecret(plainSecret);
        }

        var now = timeProvider.GetUtcNow();
        var entity = new OAuthClient
        {
            Id = Guid.NewGuid(),
            ClientId = clientId,
            ClientSecretHash = secretHash,
            Name = clientName,
            Description = string.IsNullOrWhiteSpace(command.ClientUri) ? null : command.ClientUri.Trim(),
            ClientType = clientType,
            RedirectUris = redirectUris,
            AllowedGrantTypes = grantTypes,
            AllowedScopes = grantedScopes,
            RequirePkce = true,
            RequireConsent = true,
            IsActive = true,
            IsDynamic = true,
            CreatedAt = now,
            CreatedBy = null
        };

        await clientRepository.InsertAsync(entity, cancellationToken);

        return new OAuthClientRegistrationResponse(
            ClientId: entity.ClientId,
            ClientIdIssuedAt: now.ToUnixTimeSeconds(),
            ClientName: entity.Name,
            RedirectUris: entity.RedirectUris,
            GrantTypes: entity.AllowedGrantTypes,
            ResponseTypes: responseTypes,
            TokenEndpointAuthMethod: authMethod,
            Scope: entity.AllowedScopes.Length > 0 ? string.Join(' ', entity.AllowedScopes) : null,
            ClientSecret: plainSecret,
            ClientSecretExpiresAt: plainSecret is null ? null : 0);
    }

    public async Task<IReadOnlyList<OAuthClientDto>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var clients = await clientRepository
            .QueryNoTracking()
            .Where(item => item.CreatedBy == accountId)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return clients.Select(ToDto).ToArray();
    }

    public async Task<OAuthClientDto> GetMineByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var client = await FindOwnedClientAsync(id, accountId, tracking: false, cancellationToken);

        return ToDto(client);
    }

    public async Task<OAuthClientDto> UpdateMineAsync(
        UpdateOAuthClientCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var client = await FindOwnedClientAsync(command.Id, accountId, tracking: true, cancellationToken);

        ApplyUpdate(
            client,
            command.Name,
            command.Description,
            command.RedirectUris,
            command.AllowedGrantTypes,
            command.AllowedScopes,
            command.RequirePkce,
            command.RequireConsent,
            command.IsActive);

        return ToDto(client);
    }

    public async Task<OAuthClientSecretDto> RotateMySecretAsync(
        RotateOAuthClientSecretCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var client = await FindOwnedClientAsync(command.Id, accountId, tracking: true, cancellationToken);

        return RotateSecretCore(client);
    }

    public async Task DeleteMineAsync(DeleteOAuthClientCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var client = await FindOwnedClientAsync(command.Id, accountId, tracking: true, cancellationToken);

        await DeleteClientCoreAsync(client, cancellationToken);
    }

    public Task<OAuthClient?> FindActiveByClientIdAsync(string clientId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return Task.FromResult<OAuthClient?>(null);

        var now = timeProvider.GetUtcNow();
        return clientRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.ClientId == clientId
                        && item.IsActive
                        && (item.ExpiresAt == null || item.ExpiresAt > now),
                cancellationToken);
    }

    public async Task TouchLastUsedAsync(string clientId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(clientId))
            return;

        var now = timeProvider.GetUtcNow();
        await clientRepository
            .Query()
            .Where(item => item.ClientId == clientId && item.IsDynamic && (item.LastUsedAt == null || item.LastUsedAt < now))
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.LastUsedAt, now), cancellationToken);
    }

    public async Task<int> CleanupStaleDynamicClientsAsync(CancellationToken cancellationToken = default)
    {
        var dcr = options.Value.Server.DynamicClientRegistration;
        var now = timeProvider.GetUtcNow();
        var unusedCutoff = dcr.UnusedClientExpireDays > 0 ? now.AddDays(-dcr.UnusedClientExpireDays) : (DateTimeOffset?)null;
        var inactiveCutoff = dcr.InactiveClientExpireDays > 0 ? now.AddDays(-dcr.InactiveClientExpireDays) : (DateTimeOffset?)null;

        var staleClients = await clientRepository
            .QueryNoTracking()
            .Where(item => item.IsDynamic
                           && ((item.ExpiresAt != null && item.ExpiresAt <= now)
                               || (unusedCutoff != null && item.LastUsedAt == null && item.CreatedAt <= unusedCutoff)
                               || (inactiveCutoff != null && item.LastUsedAt != null && item.LastUsedAt <= inactiveCutoff)))
            .Select(item => new { item.Id, item.ClientId })
            .ToListAsync(cancellationToken);

        if (staleClients.Count == 0)
            return 0;

        var staleIds = staleClients.Select(item => item.Id).ToArray();
        var staleClientIds = staleClients.Select(item => item.ClientId).ToArray();

        await refreshTokenRepository
            .Query()
            .Where(item => staleClientIds.Contains(item.ClientId) && item.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RevokedAt, now), cancellationToken);

        await consentRepository
            .Query()
            .Where(item => staleClientIds.Contains(item.ClientId))
            .ExecuteDeleteAsync(cancellationToken);

        return await clientRepository
            .Query()
            .Where(item => staleIds.Contains(item.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<IReadOnlyDictionary<string, string>> GetClientNamesAsync(
        IReadOnlyList<string> clientIds, CancellationToken cancellationToken = default)
    {
        if (clientIds.Count == 0)
            return new Dictionary<string, string>();

        return await clientRepository
            .QueryNoTracking()
            .Where(item => clientIds.Contains(item.ClientId))
            .ToDictionaryAsync(item => item.ClientId, item => item.Name, cancellationToken);
    }

    public bool VerifySecret(OAuthClient client, string? clientSecret)
    {
        if (client.ClientType == OAuthClientType.Public)
            return true;

        if (string.IsNullOrEmpty(client.ClientSecretHash) || string.IsNullOrEmpty(clientSecret))
            return false;

        var computedHash = HashSecret(clientSecret);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(computedHash),
            Encoding.UTF8.GetBytes(client.ClientSecretHash));
    }

    private Guid RequireCurrentUserId()
    {
        return currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");
    }

    private async Task<OAuthClient> FindOwnedClientAsync(
        Guid id, Guid accountId, bool tracking, CancellationToken cancellationToken)
    {
        var query = tracking ? clientRepository.Query() : clientRepository.QueryNoTracking();
        var client = await query.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("OAUTH_CLIENT_NOT_FOUND"), "OAUTH_CLIENT_NOT_FOUND");

        if (client.CreatedBy != accountId)
            throw new ForbiddenException(localizer.GetError("OAUTH_CLIENT_FORBIDDEN"), "OAUTH_CLIENT_FORBIDDEN");

        return client;
    }

    private void ApplyUpdate(
        OAuthClient client,
        string name,
        string? description,
        IReadOnlyList<string> redirectUris,
        IReadOnlyList<string> allowedGrantTypes,
        IReadOnlyList<string> allowedScopes,
        bool requirePkce,
        bool requireConsent,
        bool isActive)
    {
        var normalizedGrants = NormalizeList(allowedGrantTypes);
        if (client.ClientType == OAuthClientType.Public
            && normalizedGrants.Contains(OAuthServerConstants.GrantTypes.ClientCredentials, StringComparer.Ordinal))
        {
            throw new ConflictException(
                localizer.GetError("OAUTH_CLIENT_PUBLIC_GRANT_INVALID"), "OAUTH_CLIENT_PUBLIC_GRANT_INVALID");
        }

        client.Name = name.Trim();
        client.Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        client.RedirectUris = NormalizeList(redirectUris);
        client.AllowedGrantTypes = normalizedGrants;
        client.AllowedScopes = NormalizeList(allowedScopes);
        client.RequirePkce = client.ClientType == OAuthClientType.Public || requirePkce;
        client.RequireConsent = requireConsent;
        client.IsActive = isActive;
    }

    private OAuthClientSecretDto RotateSecretCore(OAuthClient client)
    {
        if (client.ClientType != OAuthClientType.Confidential)
            throw new ConflictException(
                localizer.GetError("OAUTH_CLIENT_PUBLIC_NO_SECRET"), "OAUTH_CLIENT_PUBLIC_NO_SECRET");

        var newSecret = CreateClientSecret();
        client.ClientSecretHash = HashSecret(newSecret);

        return new OAuthClientSecretDto(client.ClientId, newSecret);
    }

    private async Task DeleteClientCoreAsync(OAuthClient client, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await refreshTokenRepository
            .Query()
            .Where(item => item.ClientId == client.ClientId && item.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(item => item.RevokedAt, now), cancellationToken);

        var consents = await consentRepository
            .Query()
            .Where(item => item.ClientId == client.ClientId)
            .ToListAsync(cancellationToken);

        if (consents.Count > 0)
            await consentRepository.DeleteManyAsync(consents, cancellationToken);

        await clientRepository.DeleteAsync(client, cancellationToken);
    }

    private static OAuthClientDto ToDto(OAuthClient entity)
    {
        return new OAuthClientDto(
            entity.Id,
            entity.ClientId,
            entity.Name,
            entity.Description,
            entity.ClientType,
            entity.RedirectUris,
            entity.AllowedGrantTypes,
            entity.AllowedScopes,
            entity.RequirePkce,
            entity.RequireConsent,
            entity.IsActive,
            entity.CreatedAt,
            entity.CreatedBy);
    }

    private static string[] NormalizeList(IReadOnlyList<string> values)
    {
        return values
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }

    private static bool IsAllowedDynamicRedirectUri(string uri, OAuthDynamicClientRegistrationOptions dcr)
    {
        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
            return false;

        if (!string.IsNullOrEmpty(parsed.Fragment) || parsed.Host.Contains('*'))
            return false;

        if (parsed.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return !string.IsNullOrEmpty(parsed.Host);

        if (parsed.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            return dcr.AllowLoopbackRedirectUris && IsLoopbackHost(parsed.Host);

        if (parsed.Scheme.Equals("javascript", StringComparison.OrdinalIgnoreCase)
            || parsed.Scheme.Equals("data", StringComparison.OrdinalIgnoreCase)
            || parsed.Scheme.Equals("vbscript", StringComparison.OrdinalIgnoreCase)
            || parsed.Scheme.Equals("file", StringComparison.OrdinalIgnoreCase)
            || parsed.Scheme.Equals("blob", StringComparison.OrdinalIgnoreCase)
            || parsed.Scheme.Equals("about", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return dcr.GetEffectiveAllowedCustomRedirectSchemes()
            .Contains(parsed.Scheme, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsAllowedMetadataWebUri(string uri, bool allowLoopbackHttp)
    {
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || !string.IsNullOrEmpty(parsed.Fragment))
            return false;

        if (parsed.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            return !string.IsNullOrEmpty(parsed.Host);

        return allowLoopbackHttp
               && parsed.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
               && IsLoopbackHost(parsed.Host);
    }

    internal static bool IsLoopbackHost(string host)
    {
        if (string.IsNullOrEmpty(host))
            return false;

        var trimmed = host.Trim('[', ']');
        return trimmed.Equals("127.0.0.1", StringComparison.Ordinal)
               || trimmed.Equals("::1", StringComparison.Ordinal)
               || trimmed.Equals("localhost", StringComparison.OrdinalIgnoreCase);
    }

    private static string CreateClientId(string prefix = "void_")
    {
        var random = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return $"{prefix}{random}";
    }

    private static string CreateClientSecret()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashSecret(string secret)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));
    }
}
