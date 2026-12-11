using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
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

    Task<IReadOnlyList<OAuthClientDto>> GetMineAsync(CancellationToken cancellationToken = default);

    Task<OAuthClientDto> GetMineByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<OAuthClientDto> UpdateMineAsync(
        UpdateOAuthClientCommand command, CancellationToken cancellationToken = default);

    Task<OAuthClientSecretDto> RotateMySecretAsync(
        RotateOAuthClientSecretCommand command, CancellationToken cancellationToken = default);

    Task DeleteMineAsync(DeleteOAuthClientCommand command, CancellationToken cancellationToken = default);

    Task<OAuthClient?> FindActiveByClientIdAsync(string clientId, CancellationToken cancellationToken = default);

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

        return clientRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.ClientId == clientId && item.IsActive, cancellationToken);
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

    private static string CreateClientId()
    {
        var random = Convert.ToBase64String(RandomNumberGenerator.GetBytes(18))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return $"void_{random}";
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
