using NSubstitute;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;

namespace Void.UnitTest.Services.Identity;

public sealed class AuthenticationServiceFixture : UnitTestBase
{
    private readonly IAccountService _accountService = SubstituteFor<IAccountService>();
    private readonly IPasswordHasher _passwordHasher = SubstituteFor<IPasswordHasher>();
    private readonly ITokenService _tokenService = SubstituteFor<ITokenService>();
    private readonly AuthenticationService _service;

    public AuthenticationServiceFixture()
    {
        _passwordHasher.DummyHash.Returns("dummy-hash");
        _service = new AuthenticationService(
            _accountService,
            _passwordHasher,
            _tokenService,
            CreateLocalizer<ErrorMessages>());
    }

    [Fact]
    public async Task LoginAsync_WithValidCredentials_ReturnsTokens()
    {
        var account = CreateAccount();
        var expected = new AuthTokenDto("access-token", "refresh-token", DateTimeOffset.UtcNow.AddHours(1));

        _accountService.FindByLoginAsync("alice", Arg.Any<CancellationToken>()).Returns(account);
        _passwordHasher.Verify("Password123!", account.PasswordHash).Returns(true);
        _tokenService.CreateTokensAsync(account, Arg.Any<CancellationToken>()).Returns(expected);

        var result = await _service.LoginAsync(new LoginCommand("alice", "Password123!"), TestContext.Current.CancellationToken);

        result.ShouldBe(expected);
        await _accountService.DidNotReceive().UpdatePasswordHashAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _tokenService.Received(1).CreateTokensAsync(account, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordNeedsRehash_UpdatesPasswordHashAndReturnsTokens()
    {
        var account = CreateAccount();
        var expected = new AuthTokenDto("access-token", "refresh-token", DateTimeOffset.UtcNow.AddHours(1));

        _accountService.FindByLoginAsync("alice", Arg.Any<CancellationToken>()).Returns(account);
        _passwordHasher.Verify("Password123!", account.PasswordHash).Returns(true);
        _passwordHasher.NeedsRehash(account.PasswordHash).Returns(true);
        _passwordHasher.Hash("Password123!").Returns("upgraded-v2-hash");
        _tokenService.CreateTokensAsync(account, Arg.Any<CancellationToken>()).Returns(expected);

        var result = await _service.LoginAsync(new LoginCommand("alice", "Password123!"), TestContext.Current.CancellationToken);

        result.ShouldBe(expected);
        await _accountService.Received(1).UpdatePasswordHashAsync(account.Id, "upgraded-v2-hash", Arg.Any<CancellationToken>());
        await _tokenService.Received(1).CreateTokensAsync(account, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_WhenAccountNotFound_VerifiesDummyHash_AndThrowsInvalidCredentials()
    {
        _accountService.FindByLoginAsync("unknown", Arg.Any<CancellationToken>()).Returns((UserAccount?)null);
        _passwordHasher.Verify("Password123!", Arg.Any<string>()).Returns(false);

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.LoginAsync(new LoginCommand("unknown", "Password123!"), TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("INVALID_CREDENTIALS");
        _passwordHasher.Received(1).Verify("Password123!", Arg.Any<string>());
        await _tokenService.DidNotReceive().CreateTokensAsync(Arg.Any<UserAccount>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordInvalid_ThrowsInvalidCredentials()
    {
        var account = CreateAccount();
        _accountService.FindByLoginAsync("alice", Arg.Any<CancellationToken>()).Returns(account);
        _passwordHasher.Verify("WrongPassword!", account.PasswordHash).Returns(false);

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.LoginAsync(new LoginCommand("alice", "WrongPassword!"), TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("INVALID_CREDENTIALS");
        await _tokenService.DidNotReceive().CreateTokensAsync(Arg.Any<UserAccount>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(AccountStatus.Disabled)]
    [InlineData(AccountStatus.Locked)]
    public async Task LoginAsync_WhenAccountNotActive_ThrowsAccountDisabled(AccountStatus status)
    {
        var account = CreateAccount(status);
        _accountService.FindByLoginAsync("alice", Arg.Any<CancellationToken>()).Returns(account);
        _passwordHasher.Verify("Password123!", account.PasswordHash).Returns(true);

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.LoginAsync(new LoginCommand("alice", "Password123!"), TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("ACCOUNT_DISABLED");
        await _tokenService.DidNotReceive().CreateTokensAsync(Arg.Any<UserAccount>(), Arg.Any<CancellationToken>());
    }
//#if (EnableTwoFactorCenter)

    [Fact]
    public async Task LoginAsync_WhenTwoFactorEnabledAndCodeValid_IssuesTwoFactorAuthenticatedTokens()
    {
        var account = CreateAccount();
        var expected = new AuthTokenDto("mfa-access-token", "mfa-refresh-token", DateTimeOffset.UtcNow.AddHours(1));
        var twoFactorService = SubstituteFor<ITwoFactorService>();
        var service = new AuthenticationService(
            _accountService,
            _passwordHasher,
            _tokenService,
            CreateLocalizer<ErrorMessages>(),
            twoFactorService);

        _accountService.FindByLoginAsync("alice", Arg.Any<CancellationToken>()).Returns(account);
        _passwordHasher.Verify("Password123!", account.PasswordHash).Returns(true);
        twoFactorService.VerifyForLoginAsync(account.Id, "123456", Arg.Any<CancellationToken>()).Returns(true);
        _tokenService.CreateTokensAsync(account, true, Arg.Any<CancellationToken>()).Returns(expected);

        var result = await service.LoginAsync(
            new LoginCommand("alice", "Password123!", "123456"),
            TestContext.Current.CancellationToken);

        result.ShouldBe(expected);
        await _tokenService.Received(1).CreateTokensAsync(account, true, Arg.Any<CancellationToken>());
    }
//#endif

    private static UserAccount CreateAccount(AccountStatus status = AccountStatus.Active)
    {
        return new UserAccount
        {
            Id = DefaultUserId,
            UserName = "alice",
            Email = "alice@example.com",
            PasswordHash = "stored-hash",
            Status = status
        };
    }
}
