using FluentValidation;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Services.Identity;
using Void.IntegrationTest.Utils;
using Void.Message.Commands.Account;
using Void.Message.Enum.Account;

namespace Void.IntegrationTest.Services.Account;

public sealed class AccountRegistrationAndLoginFixture(IntegrationTestFixture fixture) : IntegrationTestBase(fixture)
{
    [Fact]
    public async Task RegisterAsync_PersistsAccountWithHashedPassword_AndReturnsDto()
    {
        var response = await SendAsync(new RegisterAccountCommand("  alice  ", "Password123!", "  alice@example.com  "));

        response.Success.ShouldBeTrue();
        response.Data.ShouldNotBeNull();
        response.Data.Id.ShouldNotBe(Guid.Empty);
        response.Data.UserName.ShouldBe("alice");
        response.Data.Email.ShouldBe("alice@example.com");

        await Run<IRepository<UserAccount>, IPasswordHasher>(async (repository, passwordHasher) =>
        {
            var entity = await repository.SingleOrDefaultAsync(x => x.Id == response.Data.Id, TestCancellationToken);

            entity.ShouldNotBeNull();
            entity.UserName.ShouldBe("alice");
            entity.Email.ShouldBe("alice@example.com");
            entity.Status.ShouldBe(AccountStatus.Active);
            entity.PasswordHash.ShouldNotBe("Password123!");
            passwordHasher.Verify("Password123!", entity.PasswordHash).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task RegisterAsync_WithDuplicateUserNameCaseInsensitive_ThrowsConflictException()
    {
        await this.RegisterAccountAsync("alice");

        var exception = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new RegisterAccountCommand("ALICE", "Password123!")));

        exception.ErrorCode.ShouldBe("ACCOUNT_EXISTS");
    }

    [Fact]
    public async Task RegisterAsync_WithDuplicateEmailCaseInsensitive_ThrowsConflictException()
    {
        await this.RegisterAccountAsync("alice", email: "alice@example.com");

        var exception = await Should.ThrowAsync<ConflictException>(() =>
            SendAsync(new RegisterAccountCommand("bob", "Password123!", "ALICE@EXAMPLE.COM")));

        exception.ErrorCode.ShouldBe("ACCOUNT_EXISTS");
    }

    [Fact]
    public async Task RegisterAsync_WithInvalidCommand_ThrowsValidationException()
    {
        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new RegisterAccountCommand("ab", "short", "bad-email")));
    }

    [Fact]
    public async Task LoginAsync_WithUserNameAndEmail_ReturnsTokensAndPersistsHashedRefreshTokens()
    {
        var account = await this.RegisterAccountAsync("alice", "Password123!", "alice@example.com");

        var userNameLogin = await SendAsync(new LoginCommand("ALICE", "Password123!"));
        userNameLogin.Success.ShouldBeTrue();
        userNameLogin.Data.ShouldNotBeNull();
        userNameLogin.Data.AccessToken.ShouldNotBeNullOrWhiteSpace();
        userNameLogin.Data.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        userNameLogin.Data.AccessTokenExpiresAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow);

        var emailLogin = await SendAsync(new LoginCommand("ALICE@EXAMPLE.COM", "Password123!"));
        emailLogin.Success.ShouldBeTrue();
        emailLogin.Data.ShouldNotBeNull();
        emailLogin.Data.AccessToken.ShouldNotBeNullOrWhiteSpace();
        emailLogin.Data.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        emailLogin.Data.AccessTokenExpiresAt.ShouldBeGreaterThan(DateTimeOffset.UtcNow);

        await Run<IRepository<UserAccountRefreshToken>>(async repository =>
        {
            var tokens = await repository.ToListAsync(x => x.AccountId == account.Id, TestCancellationToken);

            tokens.Count.ShouldBe(2);
            tokens.ShouldAllBe(token =>
                token.RevokedAt == null &&
                token.TokenHash != userNameLogin.Data.RefreshToken &&
                token.TokenHash != emailLogin.Data.RefreshToken);
        });
    }

    [Fact]
    public async Task LoginAsync_WithWrongPasswordOrUnknownAccount_ThrowsInvalidCredentials()
    {
        await this.RegisterAccountAsync("alice", "Password123!");

        var wrongPasswordException = await Should.ThrowAsync<AuthenticationException>(() =>
            SendAsync(new LoginCommand("alice", "WrongPassword123!")));
        wrongPasswordException.ErrorCode.ShouldBe("INVALID_CREDENTIALS");

        var unknownAccountException = await Should.ThrowAsync<AuthenticationException>(() =>
            SendAsync(new LoginCommand("unknown_user", "Password123!")));
        unknownAccountException.ErrorCode.ShouldBe("INVALID_CREDENTIALS");
    }

    [Fact]
    public async Task LoginAsync_WhenAccountDisabled_ThrowsAccountDisabled()
    {
        var account = await this.RegisterAccountAsync("alice", "Password123!");
        await this.UpdateAccountStatusAsync(account.Id, AccountStatus.Disabled);

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            SendAsync(new LoginCommand("alice", "Password123!")));

        exception.ErrorCode.ShouldBe("ACCOUNT_DISABLED");
    }

    [Fact]
    public async Task LoginAsync_WithEmptyCredentials_ThrowsValidationException()
    {
        await Should.ThrowAsync<ValidationException>(() =>
            SendAsync(new LoginCommand("", "")));
    }
}
