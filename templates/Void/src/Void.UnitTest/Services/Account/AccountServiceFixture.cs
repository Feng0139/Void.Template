using System.Linq.Expressions;
using NSubstitute;
using Shouldly;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Message.Commands.Account;
using Void.Message.Enum.Account;

namespace Void.UnitTest.Services.Account;

public sealed class AccountServiceFixture : UnitTestBase
{
    private readonly IRepository<UserAccount> _accountRepository = SubstituteFor<IRepository<UserAccount>>();
    private readonly IRepository<UserAccountRefreshToken> _refreshTokenRepository = SubstituteFor<IRepository<UserAccountRefreshToken>>();
    private readonly IPasswordHasher _passwordHasher = SubstituteFor<IPasswordHasher>();
    private readonly AccountService _service;

    public AccountServiceFixture()
    {
        _service = new AccountService(
            _accountRepository,
            _refreshTokenRepository,
            _passwordHasher,
            TimeProvider.System,
            CreateLocalizer<ErrorMessages>(),
            CreateCurrentUser());
    }

    [Fact]
    public async Task RegisterAsync_TrimsFields_HashesPassword_AndInsertsActiveAccount()
    {
        _accountRepository
            .AnyAsync(Arg.Any<Expression<Func<UserAccount, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _passwordHasher.Hash("Password123!").Returns("hashed-password");

        var command = new RegisterAccountCommand("  alice  ", "Password123!", "  alice@example.com  ");
        var account = await _service.RegisterAsync(command, TestContext.Current.CancellationToken);

        account.Id.ShouldNotBe(Guid.Empty);
        account.UserName.ShouldBe("alice");
        account.Email.ShouldBe("alice@example.com");
        account.PasswordHash.ShouldBe("hashed-password");
        account.Status.ShouldBe(AccountStatus.Active);
        await _accountRepository.Received(1).InsertAsync(account, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegisterAsync_WhenEmailIsWhitespace_StoresNullEmail()
    {
        _accountRepository
            .AnyAsync(Arg.Any<Expression<Func<UserAccount, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(false);
        _passwordHasher.Hash("Password123!").Returns("hashed-password");

        var account = await _service.RegisterAsync(
            new RegisterAccountCommand("alice", "Password123!", "   "),
            TestContext.Current.CancellationToken);

        account.Email.ShouldBeNull();
    }

    [Fact]
    public async Task RegisterAsync_WhenAccountAlreadyExists_ThrowsConflictException()
    {
        _accountRepository
            .AnyAsync(Arg.Any<Expression<Func<UserAccount, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var exception = await Should.ThrowAsync<ConflictException>(() =>
            _service.RegisterAsync(
                new RegisterAccountCommand("alice", "Password123!", "alice@example.com"),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("ACCOUNT_EXISTS");
        await _accountRepository.DidNotReceive().InsertAsync(Arg.Any<UserAccount>(), Arg.Any<CancellationToken>());
    }
}
