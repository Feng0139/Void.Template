using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
//#if (IsLocalAuth)
using Void.Core.Persistence.Entities.Account;
//#endif
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Repositories;
//#if (IsLocalAuth)
using Void.Message.Enum.Account;
//#endif

namespace Void.Api.Authentication.ApiKey;

public sealed class ApiKeyService(
    IRepository<SystemApiKey> systemKeyRepository,
    IRepository<UserAccountApiKey> userKeyRepository,
//#if (IsLocalAuth)
    IRepository<UserAccount> accountRepository,
//#endif
    TimeProvider timeProvider)
    : IApiKeyService
{
    public async Task<ApiKeyIdentity?> ResolveAsync(string apiKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return null;

        var keyHash = HashApiKey(apiKey);
        var now = timeProvider.GetUtcNow();

        var systemKey = await systemKeyRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                key => key.KeyHash == keyHash
                       && key.RevokedAt == null
                       && (key.ExpiresAt == null || key.ExpiresAt > now),
                cancellationToken);

        if (systemKey is not null)
            return new ApiKeyIdentity(ApiKeyKind.System, systemKey.Id, null, systemKey.Name);

        var userKey = await userKeyRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                key => key.KeyHash == keyHash
                       && key.RevokedAt == null
                       && (key.ExpiresAt == null || key.ExpiresAt > now),
                cancellationToken);

        if (userKey is not null)
        {
//#if (IsLocalAuth)
            var account = await accountRepository
                .QueryNoTracking()
                .SingleOrDefaultAsync(item => item.Id == userKey.AccountId, cancellationToken);

            if (account is null || account.Status != AccountStatus.Active)
                return null;

            return new ApiKeyIdentity(ApiKeyKind.User, userKey.Id, userKey.AccountId, account.UserName);
//#endif
/*#if (IsRemoteAuth)
            return new ApiKeyIdentity(
                ApiKeyKind.User,
                userKey.Id,
                userKey.AccountId,
                userKey.Name ?? userKey.AccountId.ToString("N"));
#endif*/
        }

        return null;
    }

    public static string HashApiKey(string apiKey)
    {
        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(apiKey)));
    }
}
