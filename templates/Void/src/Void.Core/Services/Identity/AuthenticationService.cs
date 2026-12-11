using Void.Core.Exceptions;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;
using Void.Core.DependencyInjection;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;

namespace Void.Core.Services.Identity;

public interface IAuthenticationService
{
    Task<AuthTokenDto> LoginAsync(LoginCommand command, CancellationToken cancellationToken = default);

    Task<AuthTokenDto> RefreshAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default);

    Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken = default);
}

public sealed class AuthenticationService(
    IAccountService accountService,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IStringLocalizer<ErrorMessages> localizer
//#if (EnableTwoFactorCenter)
    , ITwoFactorService? twoFactorService = null
//#endif
    )
    : IAuthenticationService, IScopedDependency
{
    public async Task<AuthTokenDto> LoginAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var account = await accountService.FindByLoginAsync(command.Login, cancellationToken);

        // Constant-time mitigation: verify against precomputed dummy hash when account is not found
        // so response timing does not leak whether the login identifier exists.
        var hashToVerify = account?.PasswordHash ?? passwordHasher.DummyHash;
        var passwordValid = passwordHasher.Verify(command.Password, hashToVerify);

        if (account is null || !passwordValid)
            throw new AuthenticationException(localizer.GetError("INVALID_CREDENTIALS"), "INVALID_CREDENTIALS");

        if (account.Status != AccountStatus.Active)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

        if (passwordHasher.NeedsRehash(account.PasswordHash))
        {
            var upgradedHash = passwordHasher.Hash(command.Password);
            await accountService.UpdatePasswordHashAsync(account.Id, upgradedHash, cancellationToken);
        }

//#if (EnableTwoFactorCenter)
        if (twoFactorService is not null)
        {
            var twoFactorAuthenticated = await twoFactorService.VerifyForLoginAsync(
                account.Id, command.TwoFactorCode, cancellationToken);
            return await tokenService.CreateTokensAsync(account, twoFactorAuthenticated, cancellationToken);
        }
//#endif

        return await tokenService.CreateTokensAsync(account, cancellationToken);
    }

    public Task<AuthTokenDto> RefreshAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        return tokenService.RefreshAsync(command.RefreshToken, cancellationToken);
    }

    public Task LogoutAsync(LogoutCommand command, CancellationToken cancellationToken = default)
    {
        return tokenService.RevokeAsync(command.RefreshToken, cancellationToken);
    }
}
