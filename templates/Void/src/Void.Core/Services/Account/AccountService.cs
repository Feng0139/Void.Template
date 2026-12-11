using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Void.Core.Caching.Identity;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
//#if (EnableRbacCenter)
using Void.Core.Services.Security;
//#endif
using Void.Message.Commands.Account;
using Void.Message.Enum.Account;

namespace Void.Core.Services.Account;

public interface IAccountService
{
    Task<UserAccount> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken = default);

    Task<UserAccount?> FindByLoginAsync(string login, CancellationToken cancellationToken = default);

    Task<UserAccount?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(ChangePasswordCommand command, CancellationToken cancellationToken = default);

    Task UpdatePasswordHashAsync(Guid accountId, string passwordHash, CancellationToken cancellationToken = default);
}

public sealed class AccountService(
    IRepository<UserAccount> accountRepository,
    IRepository<UserAccountRefreshToken> refreshTokenRepository,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider,
    IStringLocalizer<ErrorMessages> localizer,
    ICurrentUser? currentUser = null
//#if (EnableRbacCenter)
    , ISecurityBootstrapService? securityBootstrapService = null
//#endif
    , ITokenRevocationStore? tokenRevocationStore = null
    )
    : IAccountService, IScopedDependency
{
    public async Task<UserAccount> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken = default)
    {
        var userName = command.UserName.Trim();
        var email = string.IsNullOrWhiteSpace(command.Email)
            ? null
            : command.Email.Trim();

        var normalizedUserName = userName.ToLowerInvariant();
        var normalizedEmail = email?.ToLowerInvariant();

        var exists = await accountRepository.AnyAsync(
            account => account.UserName.ToLower() == normalizedUserName
                       || (normalizedEmail != null && account.Email != null && account.Email.ToLower() == normalizedEmail),
            cancellationToken);

        if (exists)
            throw new ConflictException(localizer.GetError("ACCOUNT_EXISTS"), "ACCOUNT_EXISTS");

        var account = new UserAccount
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            Email = email,
            PasswordHash = passwordHasher.Hash(command.Password),
            Status = AccountStatus.Active,
            CreatedAt = timeProvider.GetUtcNow()
        };

        await accountRepository.InsertAsync(account, cancellationToken);
//#if (EnableRbacCenter)
        if (securityBootstrapService is not null)
            await securityBootstrapService.TryClaimBootstrapSuperAdminAsync(account.Id, cancellationToken);
//#endif
        return account;
    }

    public Task<UserAccount?> FindByLoginAsync(string login, CancellationToken cancellationToken = default)
    {
        var normalizedLogin = login.Trim().ToLowerInvariant();

        return accountRepository
            .QueryNoTracking()
            .FirstOrDefaultAsync(
                account => account.UserName.ToLower() == normalizedLogin
                           || (account.Email != null && account.Email.ToLower() == normalizedLogin),
                cancellationToken);
    }

    public Task<UserAccount?> FindByIdAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        return accountRepository
            .QueryNoTracking()
            .FirstOrDefaultAsync(account => account.Id == accountId, cancellationToken);
    }

    public async Task ChangePasswordAsync(ChangePasswordCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = currentUser?.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        var account = await accountRepository
            .Query()
            .SingleOrDefaultAsync(account => account.Id == accountId, cancellationToken);

        if (account is null)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        if (account.Status != AccountStatus.Active)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

        if (!passwordHasher.Verify(command.CurrentPassword, account.PasswordHash))
            throw new AuthenticationException(localizer.GetError("INVALID_PASSWORD"), "INVALID_PASSWORD");

        account.PasswordHash = passwordHasher.Hash(command.NewPassword);

        // Revoke all existing refresh tokens and mark access tokens revoked so compromised sessions end immediately.
        var now = timeProvider.GetUtcNow();
        await refreshTokenRepository
            .Query()
            .Where(token => token.AccountId == accountId && token.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.RevokedAt, now),
                cancellationToken);

        if (tokenRevocationStore is not null)
            await tokenRevocationStore.RevokeUserTokensAsync(accountId, now, cancellationToken);
    }

    public Task UpdatePasswordHashAsync(Guid accountId, string passwordHash, CancellationToken cancellationToken = default)
    {
        return accountRepository
            .Query()
            .Where(account => account.Id == accountId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(account => account.PasswordHash, passwordHash),
                cancellationToken);
    }
}