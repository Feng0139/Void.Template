using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.Caching.Identity;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Core.Services.Security;
using Void.Message.Commands.Account;
using Void.Message.Constants.Security;
using Void.Message.Dto.Account;
using Void.Message.Dto.ApiKey;
//#if (EnableOAuthClient)
using Void.Message.Dto.OAuth;
//#endif
using Void.Message.Enum.Account;
using Void.Message.Enum.Security;
using Void.Message.Requests.Account;
using Void.Message.Responses;

namespace Void.Core.Services.Account;

public interface IAccountManagementService
{
    Task<PagedResult<AccountSummaryDto>> GetAccountsAsync(
        GetAccountListQuery query, CancellationToken cancellationToken = default);

    Task<AccountSecurityDto> GetAccountSecurityAsync(
        GetAccountSecurityQuery query, CancellationToken cancellationToken = default);

    Task<AccountCreatedDto> CreateAccountAsync(
        CreateAccountCommand command, CancellationToken cancellationToken = default);

    Task<AccountSummaryDto> UpdateAccountAsync(
        UpdateAccountCommand command, CancellationToken cancellationToken = default);

    Task<AccountSummaryDto> UpdateStatusAsync(
        UpdateAccountStatusCommand command, CancellationToken cancellationToken = default);

    Task<ResetAccountPasswordResultDto> ResetPasswordAsync(
        ResetAccountPasswordCommand command, CancellationToken cancellationToken = default);

//#if (EnableTwoFactorCenter)
    Task<RevokeAccountSessionsResultDto> ResetTwoFactorAsync(
        ResetAccountTwoFactorCommand command, CancellationToken cancellationToken = default);

//#endif
    Task<RevokeAccountSessionsResultDto> RevokeSessionsAsync(
        RevokeAccountSessionsCommand command, CancellationToken cancellationToken = default);

    Task RevokeAccountApiKeyAsync(
        RevokeAccountApiKeyCommand command, CancellationToken cancellationToken = default);

//#if (EnableOAuthClient)
    Task UnlinkAccountOAuthAsync(
        UnlinkAccountOAuthCommand command, CancellationToken cancellationToken = default);
//#endif
}

public sealed class AccountManagementService(
    IRepository<UserAccount> accountRepository,
    IRepository<UserAccountRefreshToken> refreshTokenRepository,
//#if (EnableTwoFactorCenter)
    IRepository<UserAccountTwoFactor> twoFactorRepository,
    IRepository<UserAccountTwoFactorRecoveryCode> recoveryCodeRepository,
//#endif
//#if (EnableOAuthClient)
    IRepository<UserAccountOAuthBinding> oauthBindingRepository,
//#endif
    IRepository<UserAccountApiKey> userApiKeyRepository,
    IRepository<UserRole> userRoleRepository,
    IRepository<Role> roleRepository,
    IRepository<SecurityBootstrapClaim> bootstrapClaimRepository,
    IAccountService accountService,
    IRoleService roleService,
    IUserRoleService userRoleService,
    IPasswordHasher passwordHasher,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IStringLocalizer<ErrorMessages> localizer,
    ITokenRevocationStore? tokenRevocationStore = null)
    : IAccountManagementService, IScopedDependency
{
    private const string UpperAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string LowerAlphabet = "abcdefghijkmnopqrstuvwxyz";
    private const string DigitAlphabet = "23456789";
    private const string SymbolAlphabet = "!@#$%&*-_";
    private const string FullPasswordAlphabet = UpperAlphabet + LowerAlphabet + DigitAlphabet + SymbolAlphabet;

    public async Task<PagedResult<AccountSummaryDto>> GetAccountsAsync(
        GetAccountListQuery query, CancellationToken cancellationToken = default)
    {
        var pageIndex = Math.Max(1, query.PageIndex);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var accountsQuery = accountRepository.QueryNoTracking();

        if (query.Status.HasValue)
            accountsQuery = accountsQuery.Where(account => account.Status == query.Status.Value);

        var keyword = query.Keyword?.Trim();
        if (!string.IsNullOrEmpty(keyword))
        {
            if (Guid.TryParse(keyword, out var parsedId))
            {
                accountsQuery = accountsQuery.Where(account => account.Id == parsedId);
            }
            else
            {
                var normalized = keyword.ToLowerInvariant();
                accountsQuery = accountsQuery.Where(account =>
                    account.UserName.ToLower().Contains(normalized)
                    || (account.Email != null && account.Email.ToLower().Contains(normalized)));
            }
        }

        var total = await accountsQuery.LongCountAsync(cancellationToken);
        if (total == 0)
            return new PagedResult<AccountSummaryDto>([], pageIndex, pageSize, 0);

        var accounts = await accountsQuery
            .OrderByDescending(account => account.CreatedAt)
            .ThenBy(account => account.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = await BuildAccountSummariesAsync(accounts, cancellationToken);
        return new PagedResult<AccountSummaryDto>(items, pageIndex, pageSize, total);
    }

    public async Task<AccountSecurityDto> GetAccountSecurityAsync(
        GetAccountSecurityQuery query, CancellationToken cancellationToken = default)
    {
        var account = await accountRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == query.AccountId, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        var now = timeProvider.GetUtcNow();
        var accountDto = (await BuildAccountSummariesAsync([account], cancellationToken))[0];

        var activeSessionCount = await refreshTokenRepository
            .QueryNoTracking()
            .CountAsync(
                token => token.AccountId == account.Id && token.RevokedAt == null && token.ExpiresAt > now,
                cancellationToken);

        DateTimeOffset? twoFactorEnabledAt = null;
        var recoveryCodesRemaining = 0;
//#if (EnableTwoFactorCenter)
        var twoFactor = await twoFactorRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.AccountId == account.Id, cancellationToken);

        twoFactorEnabledAt = twoFactor?.EnabledAt;
        if (twoFactorEnabledAt is not null)
        {
            recoveryCodesRemaining = await recoveryCodeRepository
                .QueryNoTracking()
                .CountAsync(code => code.AccountId == account.Id && code.UsedAt == null, cancellationToken);
        }
//#endif

//#if (EnableOAuthClient)
        var oauthBindings = await oauthBindingRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == account.Id)
            .OrderBy(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
//#endif

        var apiKeys = await userApiKeyRepository
            .QueryNoTracking()
            .Where(item => item.AccountId == account.Id)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);

        return new AccountSecurityDto(
            accountDto,
            activeSessionCount,
            twoFactorEnabledAt,
            recoveryCodesRemaining,
//#if (EnableOAuthClient)
            oauthBindings.Select(b => new OAuthBindingDto(
                b.Id,
                b.Provider,
                b.ProviderUserId,
                b.DisplayName,
                b.Email,
                b.Scope,
                !string.IsNullOrEmpty(b.AccessToken),
                !string.IsNullOrEmpty(b.RefreshToken),
                b.AccessTokenExpiresAt,
                b.CreatedAt,
                b.UpdatedAt)).ToArray(),
//#endif
            apiKeys.Select(k => new UserApiKeyDto(
                k.Id,
                k.Name,
                k.KeyHint,
                k.ExpiresAt,
                k.RevokedAt,
                k.LastUsedAt,
                k.CreatedAt)).ToArray());
    }

    public async Task<AccountCreatedDto> CreateAccountAsync(
        CreateAccountCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var roleAssignments = (command.Roles ?? [])
            .Where(item => item.RoleId != Guid.Empty)
            .GroupBy(item => item.RoleId)
            .Select(group => group.Last())
            .ToArray();
        var roleIds = roleAssignments.Select(item => item.RoleId).ToArray();

        IReadOnlyList<string> assignedRoleNames = [];
        if (roleIds.Length > 0)
        {
            if (roleIds.Contains(RoleConstants.SuperAdminId)
                && !await userRoleService.CheckUserIsSuperAdminAsync(operatorId, cancellationToken))
            {
                throw new ForbiddenException(
                    localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
            }

            var targetRoles = await roleRepository
                .QueryNoTracking()
                .Where(role => roleIds.Contains(role.Id))
                .ToListAsync(cancellationToken);

            if (targetRoles.Count != roleIds.Length)
                throw new NotFoundException(localizer.GetError("RBAC_ROLE_NOT_FOUND"), "RBAC_ROLE_NOT_FOUND");

            await roleService.EnsureNoRoleConflictsAsync(roleIds, cancellationToken);

            var now = timeProvider.GetUtcNow();
            var activeRoleIdSet = roleAssignments
                .Where(item => item.Deadline == null || item.Deadline > now)
                .Select(item => item.RoleId)
                .ToHashSet();

            assignedRoleNames = targetRoles
                .Where(role => role.Status == SecurityStatus.Enabled && activeRoleIdSet.Contains(role.Id))
                .Select(role => role.Name)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal)
                .ToArray();
        }

        string? generatedPassword = null;
        var effectivePassword = string.IsNullOrEmpty(command.Password)
            ? (generatedPassword = GenerateStrongPassword())
            : command.Password;

        var account = await accountService.RegisterAsync(
            new RegisterAccountCommand(command.UserName, effectivePassword, command.Email),
            cancellationToken);

        if (command.Status != AccountStatus.Active)
            account.Status = command.Status;

        if (roleAssignments.Length > 0)
        {
            var links = roleAssignments
                .Select(item => new UserRole
                {
                    Id = Guid.NewGuid(),
                    AccountId = account.Id,
                    RoleId = item.RoleId,
                    Deadline = item.Deadline
                })
                .ToList();

            await userRoleRepository.InsertManyAsync(links, cancellationToken);
        }

        var dto = new AccountSummaryDto(
            account.Id,
            account.UserName,
            account.Email,
            account.Status,
            TwoFactorEnabled: false,
            IsBootstrapSuperAdmin: false,
            assignedRoleNames,
            account.CreatedAt,
            account.UpdatedAt);

        return new AccountCreatedDto(dto, generatedPassword);
    }

    public async Task<AccountSummaryDto> UpdateAccountAsync(
        UpdateAccountCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);
        await GuardTargetAccountModificationAsync(operatorId, account.Id, cancellationToken);

        var userName = command.UserName.Trim();
        var email = string.IsNullOrWhiteSpace(command.Email) ? null : command.Email.Trim();
        var normalizedUserName = userName.ToLowerInvariant();
        var normalizedEmail = email?.ToLowerInvariant();

        var conflict = await accountRepository.AnyAsync(
            item => item.Id != account.Id
                    && (item.UserName.ToLower() == normalizedUserName
                        || (normalizedEmail != null && item.Email != null && item.Email.ToLower() == normalizedEmail)),
            cancellationToken);

        if (conflict)
            throw new ConflictException(localizer.GetError("ACCOUNT_EXISTS"), "ACCOUNT_EXISTS");

        account.UserName = userName;
        account.Email = email;

        var dtos = await BuildAccountSummariesAsync([account], cancellationToken);
        return dtos[0];
    }

    public async Task<AccountSummaryDto> UpdateStatusAsync(
        UpdateAccountStatusCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);

        if (account.Id == operatorId && command.Status != AccountStatus.Active)
        {
            throw new ForbiddenException(
                localizer.GetError("ACCOUNT_SELF_STATUS_FORBIDDEN"), "ACCOUNT_SELF_STATUS_FORBIDDEN");
        }

        if (command.Status != AccountStatus.Active)
        {
            var bootstrapClaim = await bootstrapClaimRepository
                .QueryNoTracking()
                .SingleOrDefaultAsync(
                    item => item.Id == RoleConstants.SuperAdminBootstrapClaim, cancellationToken);

            if (bootstrapClaim is not null && bootstrapClaim.AccountId == account.Id)
            {
                throw new ForbiddenException(
                    localizer.GetError("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED"), "RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
            }

            if (await userRoleService.CheckUserIsSuperAdminAsync(account.Id, cancellationToken))
            {
                if (!await userRoleService.CheckUserIsSuperAdminAsync(operatorId, cancellationToken))
                {
                    throw new ForbiddenException(
                        localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
                }

                if (await WouldLeaveNoActiveSuperAdminAccountAsync(account.Id, cancellationToken))
                {
                    throw new ConflictException(
                        localizer.GetError("RBAC_LAST_SUPERADMIN_REQUIRED"), "RBAC_LAST_SUPERADMIN_REQUIRED");
                }
            }
        }

        account.Status = command.Status;

        if (command.Status != AccountStatus.Active)
            await RevokeAllRefreshTokensAsync(account.Id, cancellationToken);

        var dtos = await BuildAccountSummariesAsync([account], cancellationToken);
        return dtos[0];
    }

    public async Task<ResetAccountPasswordResultDto> ResetPasswordAsync(
        ResetAccountPasswordCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);
        await GuardTargetAccountModificationAsync(operatorId, account.Id, cancellationToken);

        string? generatedPassword = null;
        var effectivePassword = string.IsNullOrEmpty(command.NewPassword)
            ? (generatedPassword = GenerateStrongPassword())
            : command.NewPassword;

        account.PasswordHash = passwordHasher.Hash(effectivePassword);
        var revokedCount = await RevokeAllRefreshTokensAsync(account.Id, cancellationToken);

        return new ResetAccountPasswordResultDto(account.Id, generatedPassword, revokedCount);
    }

//#if (EnableTwoFactorCenter)
    public async Task<RevokeAccountSessionsResultDto> ResetTwoFactorAsync(
        ResetAccountTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);
        await GuardTargetAccountModificationAsync(operatorId, account.Id, cancellationToken);

        var twoFactor = await twoFactorRepository
            .Query()
            .SingleOrDefaultAsync(item => item.AccountId == account.Id, cancellationToken)
            ?? throw new ConflictException(
                localizer.GetError("TWO_FACTOR_NOT_ENABLED"), "TWO_FACTOR_NOT_ENABLED");

        var recoveryCodes = await recoveryCodeRepository
            .Query()
            .Where(item => item.AccountId == account.Id)
            .ToListAsync(cancellationToken);

        if (recoveryCodes.Count > 0)
            await recoveryCodeRepository.DeleteManyAsync(recoveryCodes, cancellationToken);

        await twoFactorRepository.DeleteAsync(twoFactor, cancellationToken);

        var revokedCount = await RevokeAllRefreshTokensAsync(account.Id, cancellationToken);
        return new RevokeAccountSessionsResultDto(account.Id, revokedCount);
    }

//#endif
    public async Task<RevokeAccountSessionsResultDto> RevokeSessionsAsync(
        RevokeAccountSessionsCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);
        await GuardTargetAccountModificationAsync(operatorId, account.Id, cancellationToken);

        var revokedCount = await RevokeAllRefreshTokensAsync(account.Id, cancellationToken);
        return new RevokeAccountSessionsResultDto(account.Id, revokedCount);
    }

    public async Task RevokeAccountApiKeyAsync(
        RevokeAccountApiKeyCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);
        await GuardTargetAccountModificationAsync(operatorId, account.Id, cancellationToken);

        var apiKey = await userApiKeyRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.Id == command.ApiKeyId && item.AccountId == account.Id,
                cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("API_KEY_NOT_FOUND"), "API_KEY_NOT_FOUND");

        if (apiKey.RevokedAt is null)
            apiKey.RevokedAt = timeProvider.GetUtcNow();
    }

//#if (EnableOAuthClient)
    public async Task UnlinkAccountOAuthAsync(
        UnlinkAccountOAuthCommand command, CancellationToken cancellationToken = default)
    {
        var operatorId = RequireOperatorId();
        var account = await LoadTrackedAccountAsync(command.AccountId, cancellationToken);
        await GuardTargetAccountModificationAsync(operatorId, account.Id, cancellationToken);

        var normalizedProvider = command.Provider.Trim().ToLowerInvariant();
        var binding = await oauthBindingRepository
            .Query()
            .SingleOrDefaultAsync(
                item => item.AccountId == account.Id && item.Provider.ToLower() == normalizedProvider,
                cancellationToken)
            ?? throw new NotFoundException(
                localizer.GetError("OAUTH_BINDING_NOT_FOUND"), "OAUTH_BINDING_NOT_FOUND");

        await oauthBindingRepository.DeleteAsync(binding, cancellationToken);
    }

//#endif
    private Guid RequireOperatorId()
    {
        return currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");
    }

    private async Task<UserAccount> LoadTrackedAccountAsync(
        Guid accountId, CancellationToken cancellationToken)
    {
        return await accountRepository
            .Query()
            .SingleOrDefaultAsync(item => item.Id == accountId, cancellationToken)
            ?? throw new NotFoundException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");
    }

    private async Task GuardTargetAccountModificationAsync(
        Guid operatorId, Guid targetAccountId, CancellationToken cancellationToken)
    {
        var bootstrapClaim = await bootstrapClaimRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.Id == RoleConstants.SuperAdminBootstrapClaim, cancellationToken);

        if (bootstrapClaim is not null && bootstrapClaim.AccountId == targetAccountId && operatorId != targetAccountId)
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED"), "RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
        }

        if (await userRoleService.CheckUserIsSuperAdminAsync(targetAccountId, cancellationToken)
            && !await userRoleService.CheckUserIsSuperAdminAsync(operatorId, cancellationToken))
        {
            throw new ForbiddenException(
                localizer.GetError("RBAC_SUPERADMIN_REQUIRED"), "RBAC_SUPERADMIN_REQUIRED");
        }
    }

    private async Task<int> RevokeAllRefreshTokensAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var activeTokens = await refreshTokenRepository
            .Query()
            .Where(token => token.AccountId == accountId && token.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in activeTokens)
            token.RevokedAt = now;

        if (tokenRevocationStore is not null)
            await tokenRevocationStore.RevokeUserTokensAsync(accountId, now, cancellationToken);

        return activeTokens.Count;
    }

    private static string GenerateStrongPassword()
    {
        const int length = 16;
        Span<char> chars = stackalloc char[length];
        chars[0] = UpperAlphabet[RandomNumberGenerator.GetInt32(UpperAlphabet.Length)];
        chars[1] = LowerAlphabet[RandomNumberGenerator.GetInt32(LowerAlphabet.Length)];
        chars[2] = DigitAlphabet[RandomNumberGenerator.GetInt32(DigitAlphabet.Length)];
        chars[3] = SymbolAlphabet[RandomNumberGenerator.GetInt32(SymbolAlphabet.Length)];

        for (var i = 4; i < length; i++)
            chars[i] = FullPasswordAlphabet[RandomNumberGenerator.GetInt32(FullPasswordAlphabet.Length)];

        for (var i = length - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (chars[i], chars[j]) = (chars[j], chars[i]);
        }

        return new string(chars);
    }

    private async Task<IReadOnlyList<AccountSummaryDto>> BuildAccountSummariesAsync(
        IReadOnlyList<UserAccount> accounts, CancellationToken cancellationToken)
    {
        var accountIds = accounts.Select(item => item.Id).ToArray();
        var now = timeProvider.GetUtcNow();

//#if (EnableTwoFactorCenter)
        var twoFactorEnabledIds = (await twoFactorRepository
                .QueryNoTracking()
                .Where(item => accountIds.Contains(item.AccountId) && item.EnabledAt != null)
                .Select(item => item.AccountId)
                .ToListAsync(cancellationToken))
            .ToHashSet();
//#endif

        var activeUserRoles = await userRoleRepository
            .QueryNoTracking()
            .Where(item => accountIds.Contains(item.AccountId)
                           && (item.Deadline == null || item.Deadline > now))
            .ToListAsync(cancellationToken);

        var roleIds = activeUserRoles.Select(item => item.RoleId).Distinct().ToArray();
        var enabledRoleMap = roleIds.Length == 0
            ? new Dictionary<Guid, string>()
            : await roleRepository
                .QueryNoTracking()
                .Where(role => roleIds.Contains(role.Id) && role.Status == SecurityStatus.Enabled)
                .ToDictionaryAsync(role => role.Id, role => role.Name, cancellationToken);

        var rolesByAccount = activeUserRoles
            .GroupBy(item => item.AccountId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group
                    .Select(item => enabledRoleMap.GetValueOrDefault(item.RoleId))
                    .Where(name => !string.IsNullOrEmpty(name))
                    .Select(name => name!)
                    .Distinct(StringComparer.Ordinal)
                    .OrderBy(name => name, StringComparer.Ordinal)
                    .ToArray());

        var bootstrapClaim = await bootstrapClaimRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(
                item => item.Id == RoleConstants.SuperAdminBootstrapClaim, cancellationToken);

        var bootstrapAccountId = bootstrapClaim?.AccountId;

        return accounts
            .Select(account => new AccountSummaryDto(
                account.Id,
                account.UserName,
                account.Email,
                account.Status,
//#if (EnableTwoFactorCenter)
                twoFactorEnabledIds.Contains(account.Id),
//#endif
/*#if (!EnableTwoFactorCenter)
                false,
#endif*/
                bootstrapAccountId == account.Id,
                rolesByAccount.TryGetValue(account.Id, out var roles) ? roles : [],
                account.CreatedAt,
                account.UpdatedAt))
            .ToArray();
    }

    private async Task<bool> WouldLeaveNoActiveSuperAdminAccountAsync(
        Guid excludedAccountId, CancellationToken cancellationToken)
    {
        var otherSuperAdminIds = await userRoleRepository
            .QueryNoTracking()
            .Where(item => item.RoleId == RoleConstants.SuperAdminId
                           && item.AccountId != excludedAccountId
                           && item.Deadline == null)
            .Select(item => item.AccountId)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (otherSuperAdminIds.Count == 0)
            return true;

        var hasActiveOther = await accountRepository
            .QueryNoTracking()
            .AnyAsync(
                account => otherSuperAdminIds.Contains(account.Id) && account.Status == AccountStatus.Active,
                cancellationToken);

        return !hasActiveOther;
    }
}
