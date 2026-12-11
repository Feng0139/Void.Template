using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using NSubstitute;
using Shouldly;
using Void.Core.Caching.Identity;
using Void.Core.Exceptions;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.ApiKey;
using Void.Core.Persistence.Entities.Security;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Core.Services.Security;
using Void.Core.Validators.Account;
using Void.Message.Commands.Account;
using Void.Message.Constants.Security;
using Void.Message.Enum.Account;
using Void.Message.Enum.Security;
using Void.Message.Requests.Account;

namespace Void.UnitTest.Services.Account;

public sealed class AccountManagementServiceFixture : UnitTestBase
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private readonly IRepository<UserAccount> _accountRepository = SubstituteFor<IRepository<UserAccount>>();
    private readonly IRepository<UserAccountRefreshToken> _refreshTokenRepository = SubstituteFor<IRepository<UserAccountRefreshToken>>();
//#if (EnableTwoFactorCenter)
    private readonly IRepository<UserAccountTwoFactor> _twoFactorRepository = SubstituteFor<IRepository<UserAccountTwoFactor>>();
    private readonly IRepository<UserAccountTwoFactorRecoveryCode> _recoveryCodeRepository = SubstituteFor<IRepository<UserAccountTwoFactorRecoveryCode>>();
//#endif
//#if (EnableOAuthClient)
    private readonly IRepository<UserAccountOAuthBinding> _oauthBindingRepository = SubstituteFor<IRepository<UserAccountOAuthBinding>>();
//#endif
    private readonly IRepository<UserAccountApiKey> _userApiKeyRepository = SubstituteFor<IRepository<UserAccountApiKey>>();
    private readonly IRepository<UserRole> _userRoleRepository = SubstituteFor<IRepository<UserRole>>();
    private readonly IRepository<Role> _roleRepository = SubstituteFor<IRepository<Role>>();
    private readonly IRepository<SecurityBootstrapClaim> _bootstrapClaimRepository = SubstituteFor<IRepository<SecurityBootstrapClaim>>();
    private readonly IAccountService _accountService = SubstituteFor<IAccountService>();
    private readonly IRoleService _roleService = SubstituteFor<IRoleService>();
    private readonly IUserRoleService _userRoleService = SubstituteFor<IUserRoleService>();
    private readonly IPasswordHasher _passwordHasher = SubstituteFor<IPasswordHasher>();
    private readonly ITokenRevocationStore _tokenRevocationStore = SubstituteFor<ITokenRevocationStore>();
    private readonly ICurrentUser _currentUser = CreateCurrentUser();
    private readonly FixedTimeProvider _timeProvider = new(FixedNow);

    private readonly List<UserAccount> _accounts = [];
    private readonly List<UserAccountRefreshToken> _refreshTokens = [];
//#if (EnableTwoFactorCenter)
    private readonly List<UserAccountTwoFactor> _twoFactors = [];
    private readonly List<UserAccountTwoFactorRecoveryCode> _recoveryCodes = [];
//#endif
//#if (EnableOAuthClient)
    private readonly List<UserAccountOAuthBinding> _oauthBindings = [];
//#endif
    private readonly List<UserAccountApiKey> _userApiKeys = [];
    private readonly List<UserRole> _userRoles = [];
    private readonly List<Role> _roles = [];
    private readonly List<SecurityBootstrapClaim> _bootstrapClaims = [];
    private readonly AccountManagementService _service;

    public AccountManagementServiceFixture()
    {
        BindQuery(_accountRepository, _accounts);
        BindQuery(_refreshTokenRepository, _refreshTokens);
//#if (EnableTwoFactorCenter)
        BindQuery(_twoFactorRepository, _twoFactors);
        BindQuery(_recoveryCodeRepository, _recoveryCodes);
//#endif
//#if (EnableOAuthClient)
        BindQuery(_oauthBindingRepository, _oauthBindings);
//#endif
        BindQuery(_userApiKeyRepository, _userApiKeys);
        BindQuery(_userRoleRepository, _userRoles);
        BindQuery(_roleRepository, _roles);
        BindQuery(_bootstrapClaimRepository, _bootstrapClaims);

        _accountRepository.AnyAsync(Arg.Any<Expression<Func<UserAccount, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call => Task.FromResult(_accounts.Any(call.Arg<Expression<Func<UserAccount, bool>>>().Compile())));

        _userRoleRepository.InsertManyAsync(Arg.Any<IEnumerable<UserRole>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _userRoles.AddRange(call.Arg<IEnumerable<UserRole>>());
                return Task.CompletedTask;
            });

//#if (EnableTwoFactorCenter)
        _twoFactorRepository.DeleteAsync(Arg.Any<UserAccountTwoFactor>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _twoFactors.Remove(call.Arg<UserAccountTwoFactor>());
                return Task.CompletedTask;
            });

        _recoveryCodeRepository.DeleteManyAsync(Arg.Any<IEnumerable<UserAccountTwoFactorRecoveryCode>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                foreach (var item in call.Arg<IEnumerable<UserAccountTwoFactorRecoveryCode>>().ToList())
                    _recoveryCodes.Remove(item);
                return Task.CompletedTask;
            });
//#endif

//#if (EnableOAuthClient)
        _oauthBindingRepository.DeleteAsync(Arg.Any<UserAccountOAuthBinding>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _oauthBindings.Remove(call.Arg<UserAccountOAuthBinding>());
                return Task.CompletedTask;
            });
//#endif

        _passwordHasher.Hash(Arg.Any<string>())
            .Returns(call => $"HASH:{call.Arg<string>()}");

        _accountService.RegisterAsync(Arg.Any<RegisterAccountCommand>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var cmd = call.Arg<RegisterAccountCommand>();
                var created = new UserAccount
                {
                    Id = Guid.NewGuid(),
                    UserName = cmd.UserName.Trim(),
                    Email = string.IsNullOrWhiteSpace(cmd.Email) ? null : cmd.Email.Trim(),
                    PasswordHash = $"HASH:{cmd.Password}",
                    Status = AccountStatus.Active,
                    CreatedAt = FixedNow
                };
                _accounts.Add(created);
                return Task.FromResult(created);
            });

        _service = new AccountManagementService(
            _accountRepository,
            _refreshTokenRepository,
//#if (EnableTwoFactorCenter)
            _twoFactorRepository,
            _recoveryCodeRepository,
//#endif
//#if (EnableOAuthClient)
            _oauthBindingRepository,
//#endif
            _userApiKeyRepository,
            _userRoleRepository,
            _roleRepository,
            _bootstrapClaimRepository,
            _accountService,
            _roleService,
            _userRoleService,
            _passwordHasher,
            _currentUser,
            _timeProvider,
            CreateLocalizer<ErrorMessages>(),
            _tokenRevocationStore);
    }

    [Fact]
    public async Task GetAccountsAsync_FiltersByKeywordStatusAndMapsSecurityMetadata()
    {
        var bootstrapId = Guid.NewGuid();
        var normalId = Guid.NewGuid();
        var disabledId = Guid.NewGuid();

        _accounts.AddRange([
            new UserAccount { Id = bootstrapId, UserName = "root", Email = "root@void.dev", Status = AccountStatus.Active, CreatedAt = FixedNow.AddDays(-2) },
            new UserAccount { Id = normalId, UserName = "alice", Email = "alice@example.com", Status = AccountStatus.Active, CreatedAt = FixedNow.AddDays(-1) },
            new UserAccount { Id = disabledId, UserName = "bob", Email = "bob@example.com", Status = AccountStatus.Disabled, CreatedAt = FixedNow }
        ]);

        var opsRoleId = Guid.NewGuid();
        _roles.AddRange([
            new Role { Id = RoleConstants.SuperAdminId, Code = RoleConstants.SuperAdminCode, Name = "SuperAdmin", Status = SecurityStatus.Enabled },
            new Role { Id = opsRoleId, Code = "Ops", Name = "OpsAdmin", Status = SecurityStatus.Enabled }
        ]);

        _userRoles.AddRange([
            new UserRole { Id = Guid.NewGuid(), AccountId = bootstrapId, RoleId = RoleConstants.SuperAdminId },
            new UserRole { Id = Guid.NewGuid(), AccountId = normalId, RoleId = opsRoleId, Deadline = FixedNow.AddHours(2) },
            new UserRole { Id = Guid.NewGuid(), AccountId = disabledId, RoleId = opsRoleId, Deadline = FixedNow.AddHours(-1) }
        ]);

//#if (EnableTwoFactorCenter)
        _twoFactors.Add(new UserAccountTwoFactor { AccountId = bootstrapId, EnabledAt = FixedNow.AddDays(-1) });
//#endif
        _bootstrapClaims.Add(new SecurityBootstrapClaim { Id = RoleConstants.SuperAdminBootstrapClaim, AccountId = bootstrapId, CreatedAt = FixedNow.AddDays(-2) });

        var allPage = await _service.GetAccountsAsync(new GetAccountListQuery(PageIndex: 1, PageSize: 10), TestContext.Current.CancellationToken);
        allPage.Total.ShouldBe(3);
        var rootDto = allPage.Items.Single(x => x.Id == bootstrapId);
//#if (EnableTwoFactorCenter)
        rootDto.TwoFactorEnabled.ShouldBeTrue();
//#endif
        rootDto.IsBootstrapSuperAdmin.ShouldBeTrue();
        rootDto.Roles.ShouldBe(["SuperAdmin"]);

        var byKeyword = await _service.GetAccountsAsync(new GetAccountListQuery(Keyword: "alice"), TestContext.Current.CancellationToken);
        byKeyword.Total.ShouldBe(1);
        byKeyword.Items[0].Id.ShouldBe(normalId);

        var byStatus = await _service.GetAccountsAsync(new GetAccountListQuery(Status: AccountStatus.Disabled), TestContext.Current.CancellationToken);
        byStatus.Total.ShouldBe(1);
        byStatus.Items[0].Id.ShouldBe(disabledId);
    }

    [Fact]
    public async Task CreateAccountAsync_GeneratesPasswordAndAssignsRolesWithDeadlines()
    {
        var opsRoleId = Guid.NewGuid();
        var roleDeadline = FixedNow.AddDays(30);
        _roles.Add(new Role { Id = opsRoleId, Code = "Ops", Name = "OpsAdmin", Status = SecurityStatus.Enabled });

        var result = await _service.CreateAccountAsync(
            new CreateAccountCommand(
                "new_user",
                "new@void.dev",
                Password: null,
                Status: AccountStatus.Locked,
                Roles: [new CreateAccountRoleAssignment(opsRoleId, roleDeadline)]),
            TestContext.Current.CancellationToken);

        result.GeneratedPassword.ShouldNotBeNullOrWhiteSpace();
        result.GeneratedPassword!.Length.ShouldBe(16);
        result.Account.UserName.ShouldBe("new_user");
        result.Account.Email.ShouldBe("new@void.dev");
        result.Account.Status.ShouldBe(AccountStatus.Locked);
        result.Account.Roles.ShouldBe(["OpsAdmin"]);
        var persistedRole = _userRoles.ShouldHaveSingleItem();
        persistedRole.AccountId.ShouldBe(result.Account.Id);
        persistedRole.RoleId.ShouldBe(opsRoleId);
        persistedRole.Deadline.ShouldBe(roleDeadline);
    }

    [Fact]
    public async Task CreateAccountAsync_WhenNonSuperAdminAssignsSuperAdmin_ThrowsForbidden()
    {
        _roles.Add(new Role { Id = RoleConstants.SuperAdminId, Code = RoleConstants.SuperAdminCode, Name = "SuperAdmin", Status = SecurityStatus.Enabled });
        _userRoleService.CheckUserIsSuperAdminAsync(DefaultUserId, Arg.Any<CancellationToken>()).Returns(false);

        var ex = await Should.ThrowAsync<ForbiddenException>(() =>
            _service.CreateAccountAsync(
                new CreateAccountCommand(
                    "escalate",
                    null,
                    "StrongPass123!",
                    AccountStatus.Active,
                    [new CreateAccountRoleAssignment(RoleConstants.SuperAdminId)]),
                TestContext.Current.CancellationToken));

        ex.ErrorCode.ShouldBe("RBAC_SUPERADMIN_REQUIRED");
    }

    [Fact]
    public async Task UpdateAccountAsync_UpdatesUserNameAndEmail_AndRejectsDuplicate()
    {
        var targetId = Guid.NewGuid();
        var existingOtherId = Guid.NewGuid();
        _accounts.AddRange([
            new UserAccount { Id = targetId, UserName = "alice", Email = "old@void.dev", Status = AccountStatus.Active, CreatedAt = FixedNow },
            new UserAccount { Id = existingOtherId, UserName = "taken_user", Email = "taken@void.dev", Status = AccountStatus.Active, CreatedAt = FixedNow }
        ]);

        var updated = await _service.UpdateAccountAsync(
            new UpdateAccountCommand(targetId, "alice_new", "new@void.dev"),
            TestContext.Current.CancellationToken);

        updated.UserName.ShouldBe("alice_new");
        updated.Email.ShouldBe("new@void.dev");

        var conflict = await Should.ThrowAsync<ConflictException>(() =>
            _service.UpdateAccountAsync(
                new UpdateAccountCommand(targetId, "taken_user", null),
                TestContext.Current.CancellationToken));
        conflict.ErrorCode.ShouldBe("ACCOUNT_EXISTS");
    }

    [Fact]
    public async Task SensitiveMaintenance_WhenOtherAdminTargetsBootstrapSuperAdmin_ThrowsForbidden()
    {
        var bootstrapId = Guid.NewGuid();
        _accounts.Add(new UserAccount { Id = bootstrapId, UserName = "root", Status = AccountStatus.Active, CreatedAt = FixedNow });
        _bootstrapClaims.Add(new SecurityBootstrapClaim { Id = RoleConstants.SuperAdminBootstrapClaim, AccountId = bootstrapId, CreatedAt = FixedNow });

        (await Should.ThrowAsync<ForbiddenException>(() =>
            _service.UpdateAccountAsync(new UpdateAccountCommand(bootstrapId, "hacked", null), TestContext.Current.CancellationToken)))
            .ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

        (await Should.ThrowAsync<ForbiddenException>(() =>
            _service.ResetPasswordAsync(new ResetAccountPasswordCommand(bootstrapId, null), TestContext.Current.CancellationToken)))
            .ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");

//#if (EnableTwoFactorCenter)
        (await Should.ThrowAsync<ForbiddenException>(() =>
            _service.ResetTwoFactorAsync(new ResetAccountTwoFactorCommand(bootstrapId), TestContext.Current.CancellationToken)))
            .ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
//#endif

        (await Should.ThrowAsync<ForbiddenException>(() =>
            _service.RevokeSessionsAsync(new RevokeAccountSessionsCommand(bootstrapId), TestContext.Current.CancellationToken)))
            .ErrorCode.ShouldBe("RBAC_BOOTSTRAP_SUPERADMIN_PROTECTED");
    }

    [Fact]
    public async Task ResetPasswordAsync_GeneratesPasswordAndRevokesSessionsAndAccessTokens()
    {
        var targetId = Guid.NewGuid();
        var account = new UserAccount { Id = targetId, UserName = "alice", PasswordHash = "OLD", Status = AccountStatus.Active, CreatedAt = FixedNow };
        _accounts.Add(account);
        var activeToken = new UserAccountRefreshToken { Id = Guid.NewGuid(), AccountId = targetId, ExpiresAt = FixedNow.AddDays(1), RevokedAt = null };
        _refreshTokens.Add(activeToken);

        var result = await _service.ResetPasswordAsync(
            new ResetAccountPasswordCommand(targetId, NewPassword: null),
            TestContext.Current.CancellationToken);

        result.GeneratedPassword.ShouldNotBeNullOrWhiteSpace();
        result.RevokedSessionCount.ShouldBe(1);
        account.PasswordHash.ShouldBe($"HASH:{result.GeneratedPassword}");
        activeToken.RevokedAt.ShouldBe(FixedNow);
        await _tokenRevocationStore.Received(1).RevokeUserTokensAsync(targetId, FixedNow, Arg.Any<CancellationToken>());
    }

//#if (EnableTwoFactorCenter)
    [Fact]
    public async Task ResetTwoFactorAsync_RemovesTwoFactorRecoveryCodesAndRevokesSessions()
    {
        var targetId = Guid.NewGuid();
        _accounts.Add(new UserAccount { Id = targetId, UserName = "alice", Status = AccountStatus.Active, CreatedAt = FixedNow });
        _twoFactors.Add(new UserAccountTwoFactor { AccountId = targetId, Secret = "ENC", SetupAt = FixedNow.AddDays(-2), EnabledAt = FixedNow.AddDays(-1) });
        _recoveryCodes.Add(new UserAccountTwoFactorRecoveryCode { Id = Guid.NewGuid(), AccountId = targetId, CodeHash = "H1", CreatedAt = FixedNow });
        var activeToken = new UserAccountRefreshToken { Id = Guid.NewGuid(), AccountId = targetId, ExpiresAt = FixedNow.AddDays(1), RevokedAt = null };
        _refreshTokens.Add(activeToken);

        var result = await _service.ResetTwoFactorAsync(
            new ResetAccountTwoFactorCommand(targetId),
            TestContext.Current.CancellationToken);

        result.RevokedSessionCount.ShouldBe(1);
        _twoFactors.ShouldBeEmpty();
        _recoveryCodes.ShouldBeEmpty();
        activeToken.RevokedAt.ShouldBe(FixedNow);
        await _tokenRevocationStore.Received(1).RevokeUserTokensAsync(targetId, FixedNow, Arg.Any<CancellationToken>());

        var secondCall = await Should.ThrowAsync<ConflictException>(() =>
            _service.ResetTwoFactorAsync(new ResetAccountTwoFactorCommand(targetId), TestContext.Current.CancellationToken));
        secondCall.ErrorCode.ShouldBe("TWO_FACTOR_NOT_ENABLED");
    }
//#endif

    [Fact]
    public async Task GetAccountSecurity_And_RevokeCredentials_OperateCleanly()
    {
        var targetId = Guid.NewGuid();
        var keyId = Guid.NewGuid();
        _accounts.Add(new UserAccount { Id = targetId, UserName = "alice", Status = AccountStatus.Active, CreatedAt = FixedNow });
        _refreshTokens.Add(new UserAccountRefreshToken { Id = Guid.NewGuid(), AccountId = targetId, ExpiresAt = FixedNow.AddHours(2), RevokedAt = null });
//#if (EnableOAuthClient)
        _oauthBindings.Add(new UserAccountOAuthBinding { Id = Guid.NewGuid(), AccountId = targetId, Provider = "discord", ProviderUserId = "12345", DisplayName = "AliceDiscord", AccessToken = "ENC", CreatedAt = FixedNow });
//#endif
        _userApiKeys.Add(new UserAccountApiKey { Id = keyId, AccountId = targetId, Name = "cli", KeyHash = "KH", KeyHint = "uk_1234••••abcd", CreatedAt = FixedNow });

        var security = await _service.GetAccountSecurityAsync(new GetAccountSecurityQuery(targetId), TestContext.Current.CancellationToken);
        security.ActiveSessionCount.ShouldBe(1);
//#if (EnableOAuthClient)
        security.OAuthBindings.ShouldHaveSingleItem().Provider.ShouldBe("discord");
//#endif
        security.ApiKeys.ShouldHaveSingleItem().KeyHint.ShouldBe("uk_1234••••abcd");

        await _service.RevokeAccountApiKeyAsync(new RevokeAccountApiKeyCommand(targetId, keyId), TestContext.Current.CancellationToken);
        _userApiKeys.Single().RevokedAt.ShouldBe(FixedNow);

//#if (EnableOAuthClient)
        await _service.UnlinkAccountOAuthAsync(new UnlinkAccountOAuthCommand(targetId, "Discord"), TestContext.Current.CancellationToken);
        _oauthBindings.ShouldBeEmpty();
//#endif
    }

    [Fact]
    public async Task UpdateStatusAsync_EnforcesSelfBootstrapAndLastSuperAdminGuards()
    {
        _accounts.Add(new UserAccount { Id = DefaultUserId, UserName = "admin", Status = AccountStatus.Active, CreatedAt = FixedNow });
        (await Should.ThrowAsync<ForbiddenException>(() =>
            _service.UpdateStatusAsync(new UpdateAccountStatusCommand(DefaultUserId, AccountStatus.Disabled), TestContext.Current.CancellationToken)))
            .ErrorCode.ShouldBe("ACCOUNT_SELF_STATUS_FORBIDDEN");

        var targetId = Guid.NewGuid();
        _accounts.Add(new UserAccount { Id = targetId, UserName = "admin2", Status = AccountStatus.Active, CreatedAt = FixedNow });
        _userRoles.Add(new UserRole { Id = Guid.NewGuid(), AccountId = targetId, RoleId = RoleConstants.SuperAdminId });
        _userRoleService.CheckUserIsSuperAdminAsync(targetId, Arg.Any<CancellationToken>()).Returns(true);
        _userRoleService.CheckUserIsSuperAdminAsync(DefaultUserId, Arg.Any<CancellationToken>()).Returns(true);

        (await Should.ThrowAsync<ConflictException>(() =>
            _service.UpdateStatusAsync(new UpdateAccountStatusCommand(targetId, AccountStatus.Disabled), TestContext.Current.CancellationToken)))
            .ErrorCode.ShouldBe("RBAC_LAST_SUPERADMIN_REQUIRED");
    }

    [Fact]
    public void AccountManagementCommandValidators_EnforceRules()
    {
        var localizer = CreateLocalizer<ValidationMessages>();

        var statusValidator = new UpdateAccountStatusCommandValidator(localizer);
        statusValidator.Validate(new UpdateAccountStatusCommand(Guid.Empty, AccountStatus.Active)).IsValid.ShouldBeFalse();
        statusValidator.Validate(new UpdateAccountStatusCommand(Guid.NewGuid(), (AccountStatus)99)).IsValid.ShouldBeFalse();
        statusValidator.Validate(new UpdateAccountStatusCommand(Guid.NewGuid(), AccountStatus.Locked)).IsValid.ShouldBeTrue();

        var createValidator = new CreateAccountCommandValidator(localizer);
        createValidator.Validate(new CreateAccountCommand("ab")).IsValid.ShouldBeFalse();
        createValidator.Validate(new CreateAccountCommand("goodname", Password: "short")).IsValid.ShouldBeFalse();
        createValidator.Validate(new CreateAccountCommand("goodname", Email: "not-email")).IsValid.ShouldBeFalse();
        createValidator.Validate(new CreateAccountCommand("goodname", Email: "ok@void.dev", Password: null)).IsValid.ShouldBeTrue();

        var resetValidator = new ResetAccountPasswordCommandValidator(localizer);
        resetValidator.Validate(new ResetAccountPasswordCommand(Guid.NewGuid(), "1234567")).IsValid.ShouldBeFalse();
        resetValidator.Validate(new ResetAccountPasswordCommand(Guid.NewGuid(), null)).IsValid.ShouldBeTrue();
        resetValidator.Validate(new ResetAccountPasswordCommand(Guid.NewGuid(), "12345678")).IsValid.ShouldBeTrue();
    }

    private static void BindQuery<T>(IRepository<T> repository, List<T> backing) where T : class, Void.Core.Persistence.Entities.IEntity
    {
        repository.Query().Returns(_ => new TestAsyncEnumerable<T>(backing));
        repository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<T>(backing));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestAsyncEnumerable<T> : EnumerableQuery<T>, IAsyncEnumerable<T>, IQueryable<T>
    {
        public TestAsyncEnumerable(IEnumerable<T> enumerable) : base(enumerable)
        {
        }

        public TestAsyncEnumerable(Expression expression) : base(expression)
        {
        }

        IQueryProvider IQueryable.Provider => new TestAsyncQueryProvider<T>(this);

        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            return new TestAsyncEnumerator<T>(this.AsEnumerable().GetEnumerator());
        }
    }

    private sealed class TestAsyncQueryProvider<TEntity>(IQueryProvider inner) : IAsyncQueryProvider
    {
        public IQueryable CreateQuery(Expression expression) => new TestAsyncEnumerable<TEntity>(expression);

        public IQueryable<TElement> CreateQuery<TElement>(Expression expression) => new TestAsyncEnumerable<TElement>(expression);

        public object? Execute(Expression expression) => inner.Execute(expression);

        public TResult Execute<TResult>(Expression expression) => inner.Execute<TResult>(expression);

        public TResult ExecuteAsync<TResult>(Expression expression, CancellationToken cancellationToken = default)
        {
            var expectedResultType = typeof(TResult).GetGenericArguments()[0];
            var executeMethod = typeof(IQueryProvider)
                .GetMethods()
                .Single(method => method.Name == nameof(IQueryProvider.Execute)
                                  && method.IsGenericMethod
                                  && method.GetParameters().Length == 1)
                .MakeGenericMethod(expectedResultType);

            var executionResult = executeMethod.Invoke(inner, [expression]);
            return (TResult)typeof(Task)
                .GetMethod(nameof(Task.FromResult))!
                .MakeGenericMethod(expectedResultType)
                .Invoke(null, [executionResult])!;
        }
    }

    private sealed class TestAsyncEnumerator<T>(IEnumerator<T> inner) : IAsyncEnumerator<T>
    {
        public T Current => inner.Current;

        public ValueTask<bool> MoveNextAsync() => ValueTask.FromResult(inner.MoveNext());

        public ValueTask DisposeAsync()
        {
            inner.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
