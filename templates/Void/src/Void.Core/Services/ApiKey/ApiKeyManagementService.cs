using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Void.Core.Caching.ApiKey;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.ApiKey;
//#if (EnableRbacCenter)
using Void.Core.Persistence.Entities.Security;
//#endif
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Message.Commands.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Enum.Account;
using Void.Message.Enum.ApiKey;
using Void.Message.Requests.ApiKey;

namespace Void.Core.Services.ApiKey;

public interface IApiKeyManagementService
{
    Task<IReadOnlyList<SystemApiKeyDto>> GetSystemKeysAsync(
        GetSystemApiKeysQuery query, CancellationToken cancellationToken = default);

    Task<SystemApiKeyCreatedDto> CreateSystemKeyAsync(
        CreateSystemApiKeyCommand command, CancellationToken cancellationToken = default);

    Task RevokeSystemKeyAsync(RevokeSystemApiKeyCommand command, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserApiKeyDto>> GetMyKeysAsync(
        GetMyApiKeysQuery query, CancellationToken cancellationToken = default);

    Task<UserApiKeyCreatedDto> CreateMyKeyAsync(
        CreateMyApiKeyCommand command, CancellationToken cancellationToken = default);

    Task RevokeMyKeyAsync(RevokeMyApiKeyCommand command, CancellationToken cancellationToken = default);

    Task<ApiKeyVerificationResultDto> VerifyApiKeyAsync(
        VerifyApiKeyQuery query, CancellationToken cancellationToken = default);

    Task<int> CleanupInactiveKeysAsync(CancellationToken cancellationToken = default);
}

public sealed class ApiKeyManagementService(
    IRepository<SystemApiKey> systemKeyRepository,
    IRepository<UserAccountApiKey> userKeyRepository,
    IRepository<UserAccount> accountRepository,
//#if (EnableRbacCenter)
    IRepository<SystemApiKeyRole> systemApiKeyRoleRepository,
//#endif
    IApiKeyActivityTracker activityTracker,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<ApiKeyOptions> apiKeyOptions,
    IStringLocalizer<ErrorMessages> localizer,
    ILogger<ApiKeyManagementService> logger)
    : IApiKeyManagementService, IScopedDependency
{
    private const string SystemKeyPrefix = "sk_";
    private const string UserKeyPrefix = "uk_";
    private const int KeyEntropyBytes = 32;

    public async Task<IReadOnlyList<SystemApiKeyDto>> GetSystemKeysAsync(
        GetSystemApiKeysQuery query, CancellationToken cancellationToken = default)
    {
        var keys = systemKeyRepository.QueryNoTracking();
        if (!query.IncludeRevoked)
            keys = keys.Where(item => item.RevokedAt == null);

        var items = await keys
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(ToDto).ToArray();
    }

    public async Task<SystemApiKeyCreatedDto> CreateSystemKeyAsync(
        CreateSystemApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var rawKey = GenerateRawKey(SystemKeyPrefix);
        var entity = new SystemApiKey
        {
            Id = Guid.NewGuid(),
            Name = command.Name.Trim(),
            KeyHash = HashApiKey(rawKey),
            KeyHint = BuildKeyHint(rawKey),
            ExpiresAt = command.ExpiresAt,
            CreatedAt = now
        };

        await systemKeyRepository.InsertAsync(entity, cancellationToken);

        return new SystemApiKeyCreatedDto(ToDto(entity), rawKey);
    }

    public async Task RevokeSystemKeyAsync(
        RevokeSystemApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        var entity = await systemKeyRepository
            .Query()
            .SingleOrDefaultAsync(item => item.Id == command.Id, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("API_KEY_NOT_FOUND"), "API_KEY_NOT_FOUND");

        if (entity.RevokedAt is null)
            entity.RevokedAt = timeProvider.GetUtcNow();

//#if (EnableRbacCenter)
        var assignedRoles = await systemApiKeyRoleRepository
            .Query()
            .Where(item => item.SystemApiKeyId == entity.Id)
            .ToListAsync(cancellationToken);

        if (assignedRoles.Count > 0)
            await systemApiKeyRoleRepository.DeleteManyAsync(assignedRoles, cancellationToken);
//#endif
    }

    public async Task<IReadOnlyList<UserApiKeyDto>> GetMyKeysAsync(
        GetMyApiKeysQuery query, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();

        var keys = userKeyRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == accountId);

        if (!query.IncludeRevoked)
            keys = keys.Where(item => item.RevokedAt == null);

        var items = await keys
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return items.Select(ToDto).ToArray();
    }

    public async Task<UserApiKeyCreatedDto> CreateMyKeyAsync(
        CreateMyApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var now = timeProvider.GetUtcNow();
        var rawKey = GenerateRawKey(UserKeyPrefix);
        var name = string.IsNullOrWhiteSpace(command.Name) ? null : command.Name.Trim();

        var entity = new UserAccountApiKey
        {
            Id = Guid.NewGuid(),
            AccountId = accountId,
            Name = name,
            KeyHash = HashApiKey(rawKey),
            KeyHint = BuildKeyHint(rawKey),
            ExpiresAt = command.ExpiresAt,
            CreatedAt = now
        };

        await userKeyRepository.InsertAsync(entity, cancellationToken);

        return new UserApiKeyCreatedDto(ToDto(entity), rawKey);
    }

    public async Task RevokeMyKeyAsync(
        RevokeMyApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();

        var entity = await userKeyRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.Id == command.Id && item.AccountId == accountId,
                cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("API_KEY_NOT_FOUND"), "API_KEY_NOT_FOUND");

        if (entity.RevokedAt is null)
            entity.RevokedAt = timeProvider.GetUtcNow();
    }

    public async Task<int> CleanupInactiveKeysAsync(CancellationToken cancellationToken = default)
    {
        var retentionDays = apiKeyOptions.Value.InactiveKeyRetentionDays;
        if (retentionDays <= 0)
            return 0;

        var cutoff = timeProvider.GetUtcNow().AddDays(-retentionDays);

        var staleSystemIds = await systemKeyRepository
            .QueryNoTracking()
            .Where(item => (item.RevokedAt != null && item.RevokedAt <= cutoff)
                           || (item.ExpiresAt != null && item.ExpiresAt <= cutoff))
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);

        var removedSystem = 0;
        if (staleSystemIds.Count > 0)
        {
//#if (EnableRbacCenter)
            await systemApiKeyRoleRepository
                .Query()
                .Where(item => staleSystemIds.Contains(item.SystemApiKeyId))
                .ExecuteDeleteAsync(cancellationToken);
//#endif

            removedSystem = await systemKeyRepository
                .Query()
                .Where(item => staleSystemIds.Contains(item.Id))
                .ExecuteDeleteAsync(cancellationToken);
        }

        var removedUser = await userKeyRepository
            .Query()
            .Where(item => (item.RevokedAt != null && item.RevokedAt <= cutoff)
                           || (item.ExpiresAt != null && item.ExpiresAt <= cutoff))
            .ExecuteDeleteAsync(cancellationToken);

        return removedSystem + removedUser;
    }

    public async Task<ApiKeyVerificationResultDto> VerifyApiKeyAsync(
        VerifyApiKeyQuery query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query.ApiKey))
            return ApiKeyVerificationResultDto.Invalid;

        var keyHash = HashApiKey(query.ApiKey);
        var now = timeProvider.GetUtcNow();

        var systemKey = await systemKeyRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                key => key.KeyHash == keyHash
                       && key.RevokedAt == null
                       && (key.ExpiresAt == null || key.ExpiresAt > now),
                cancellationToken);

        if (systemKey is not null)
        {
            await TrackUsageAsync(ApiKeySource.System, systemKey.Id, now, cancellationToken);
            return new ApiKeyVerificationResultDto(
                true,
                ApiKeyKind.System,
                systemKey.Id,
                null,
                systemKey.Name,
                systemKey.ExpiresAt);
        }

        var userKey = await userKeyRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                key => key.KeyHash == keyHash
                       && key.RevokedAt == null
                       && (key.ExpiresAt == null || key.ExpiresAt > now),
                cancellationToken);

        if (userKey is null)
            return ApiKeyVerificationResultDto.Invalid;

        var account = await accountRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == userKey.AccountId, cancellationToken);

        if (account is null || account.Status != AccountStatus.Active)
            return ApiKeyVerificationResultDto.Invalid;

        await TrackUsageAsync(ApiKeySource.User, userKey.Id, now, cancellationToken);
        return new ApiKeyVerificationResultDto(
            true,
            ApiKeyKind.User,
            userKey.Id,
            userKey.AccountId,
            account.UserName,
            userKey.ExpiresAt);
    }

    private async Task TrackUsageAsync(
        ApiKeySource source, Guid keyId, DateTimeOffset usedAt, CancellationToken cancellationToken)
    {
        // Record usage cheaply (Redis) instead of writing to the DB on every request.
        // Best-effort: never let tracking failure break authentication.
        try
        {
            await activityTracker.TouchAsync(source, keyId, usedAt, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to record API key usage for key {KeyId}.", keyId);
        }
    }

    public static string HashApiKey(string apiKey)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
    }

    public static string BuildKeyHint(string rawKey)
    {
        if (string.IsNullOrEmpty(rawKey) || rawKey.Length <= 11)
            return "••••••••";

        return $"{rawKey[..7]}••••{rawKey[^4..]}";
    }

    private Guid RequireCurrentUserId()
    {
        return currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");
    }

    private static string GenerateRawKey(string prefix)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(KeyEntropyBytes))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        return prefix + token;
    }

    private static SystemApiKeyDto ToDto(SystemApiKey entity)
    {
        return new SystemApiKeyDto(
            entity.Id,
            entity.Name,
            entity.KeyHint,
            entity.ExpiresAt,
            entity.RevokedAt,
            entity.LastUsedAt,
            entity.CreatedAt);
    }

    private static UserApiKeyDto ToDto(UserAccountApiKey entity)
    {
        return new UserApiKeyDto(
            entity.Id,
            entity.Name,
            entity.KeyHint,
            entity.ExpiresAt,
            entity.RevokedAt,
            entity.LastUsedAt,
            entity.CreatedAt);
    }
}
