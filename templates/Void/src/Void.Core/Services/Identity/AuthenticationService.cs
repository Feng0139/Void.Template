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
    IStringLocalizer<ErrorMessages> localizer)
    : IAuthenticationService, IScopedDependency
{
    // Constant-time mitigation: precomputed valid v1 PBKDF2 hash used when an account is not found
    // so response timing does not leak whether the login identifier exists.
    private static readonly string DummyPasswordHash = new PasswordHasher().Hash("Void.Template.Dummy.Password!");

    public async Task<AuthTokenDto> LoginAsync(LoginCommand command, CancellationToken cancellationToken = default)
    {
        var account = await accountService.FindByLoginAsync(command.Login, cancellationToken);

        var hashToVerify = account?.PasswordHash ?? DummyPasswordHash;
        var passwordValid = passwordHasher.Verify(command.Password, hashToVerify);

        if (account is null || !passwordValid)
            throw new AuthenticationException(localizer.GetError("INVALID_CREDENTIALS"), "INVALID_CREDENTIALS");

        if (account.Status != AccountStatus.Active)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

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
