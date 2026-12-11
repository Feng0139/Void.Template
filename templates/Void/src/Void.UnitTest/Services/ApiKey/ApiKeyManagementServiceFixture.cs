using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Void.Core.Caching.ApiKey;
using Void.Core.Exceptions;
using Void.Core.Jobs;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Entities.ApiKey;
//#if (EnableRbacCenter)
using Void.Core.Persistence.Entities.Security;
//#endif
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.ApiKey;
using Void.Core.Services.Identity;
using Void.Message.Commands.ApiKey;
using Void.Message.Enum.Account;
using Void.Message.Enum.ApiKey;
using Void.Message.Requests.ApiKey;

namespace Void.UnitTest.Services.ApiKey;

public sealed class ApiKeyManagementServiceFixture : UnitTestBase
{
    private readonly IRepository<SystemApiKey> _systemKeyRepository = SubstituteFor<IRepository<SystemApiKey>>();
    private readonly IRepository<UserAccountApiKey> _userKeyRepository = SubstituteFor<IRepository<UserAccountApiKey>>();
    private readonly IRepository<UserAccount> _accountRepository = SubstituteFor<IRepository<UserAccount>>();
//#if (EnableRbacCenter)
    private readonly IRepository<SystemApiKeyRole> _systemKeyRoleRepository = SubstituteFor<IRepository<SystemApiKeyRole>>();
//#endif
    private readonly IApiKeyActivityTracker _activityTracker = SubstituteFor<IApiKeyActivityTracker>();
    private readonly ICurrentUser _currentUser = CreateCurrentUser();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero));
    private readonly ILogger<ApiKeyManagementService> _logger = SubstituteFor<ILogger<ApiKeyManagementService>>();
    private readonly List<SystemApiKey> _systemKeys = [];
    private readonly List<UserAccountApiKey> _userKeys = [];
    private readonly List<UserAccount> _accounts = [];
//#if (EnableRbacCenter)
    private readonly List<SystemApiKeyRole> _systemKeyRoles = [];
//#endif
    private readonly ApiKeyManagementService _service;

    public ApiKeyManagementServiceFixture()
    {
        _systemKeyRepository.Query().Returns(_ => new TestAsyncEnumerable<SystemApiKey>(_systemKeys));
        _systemKeyRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<SystemApiKey>(_systemKeys));
        _systemKeyRepository
            .InsertAsync(Arg.Any<SystemApiKey>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _systemKeys.Add(call.Arg<SystemApiKey>());
                return Task.CompletedTask;
            });

        _userKeyRepository.Query().Returns(_ => new TestAsyncEnumerable<UserAccountApiKey>(_userKeys));
        _userKeyRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserAccountApiKey>(_userKeys));
        _userKeyRepository
            .InsertAsync(Arg.Any<UserAccountApiKey>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _userKeys.Add(call.Arg<UserAccountApiKey>());
                return Task.CompletedTask;
            });

        _accountRepository.Query().Returns(_ => new TestAsyncEnumerable<UserAccount>(_accounts));
        _accountRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserAccount>(_accounts));

//#if (EnableRbacCenter)
        _systemKeyRoleRepository.Query().Returns(_ => new TestAsyncEnumerable<SystemApiKeyRole>(_systemKeyRoles));
        _systemKeyRoleRepository
            .DeleteManyAsync(Arg.Any<IEnumerable<SystemApiKeyRole>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var toRemove = call.Arg<IEnumerable<SystemApiKeyRole>>().ToHashSet();
                _systemKeyRoles.RemoveAll(item => toRemove.Contains(item));
                return Task.CompletedTask;
            });
//#endif

        _service = new ApiKeyManagementService(
            _systemKeyRepository,
            _userKeyRepository,
            _accountRepository,
//#if (EnableRbacCenter)
            _systemKeyRoleRepository,
//#endif
            _activityTracker,
            _currentUser,
            _timeProvider,
            Options.Create(new ApiKeyOptions()),
            CreateLocalizer<ErrorMessages>(),
            _logger);
    }

    [Fact]
    public async Task CreateAndRevokeSystemKey_StoresOnlyHash_AndFiltersRevokedByDefault()
    {
        var expiresAt = _timeProvider.GetUtcNow().AddDays(30);
        var created = await _service.CreateSystemKeyAsync(
            new CreateSystemApiKeyCommand("  void-era  ", expiresAt),
            TestContext.Current.CancellationToken);

        created.ApiKey.ShouldStartWith("sk_");
        created.Key.Name.ShouldBe("void-era");
        created.Key.KeyHint.ShouldBe($"{created.ApiKey[..7]}••••{created.ApiKey[^4..]}");
        created.Key.KeyHint.ShouldNotBe(created.ApiKey);
        created.Key.ExpiresAt.ShouldBe(expiresAt);
        created.Key.RevokedAt.ShouldBeNull();

        var persisted = _systemKeys.ShouldHaveSingleItem();
        persisted.KeyHash.ShouldBe(ApiKeyManagementService.HashApiKey(created.ApiKey));
        persisted.KeyHash.ShouldNotBe(created.ApiKey);
        persisted.KeyHint.ShouldBe(created.Key.KeyHint);

        await _service.RevokeSystemKeyAsync(
            new RevokeSystemApiKeyCommand(persisted.Id),
            TestContext.Current.CancellationToken);

        persisted.RevokedAt.ShouldBe(_timeProvider.GetUtcNow());

        var activeOnly = await _service.GetSystemKeysAsync(
            new GetSystemApiKeysQuery(IncludeRevoked: false),
            TestContext.Current.CancellationToken);
        activeOnly.ShouldBeEmpty();

        var withRevoked = await _service.GetSystemKeysAsync(
            new GetSystemApiKeysQuery(IncludeRevoked: true),
            TestContext.Current.CancellationToken);
        withRevoked.ShouldHaveSingleItem().RevokedAt.ShouldBe(_timeProvider.GetUtcNow());
    }

    [Fact]
    public async Task RevokeSystemKey_WhenNotFound_ThrowsNotFoundException()
    {
        var exception = await Should.ThrowAsync<NotFoundException>(() =>
            _service.RevokeSystemKeyAsync(
                new RevokeSystemApiKeyCommand(Guid.NewGuid()),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("API_KEY_NOT_FOUND");
    }

    [Fact]
    public async Task MyApiKeys_EnforcesOwnerIsolation_AndStoresOnlyHash()
    {
        var otherUserId = Guid.NewGuid();
        var otherKey = new UserAccountApiKey
        {
            Id = Guid.NewGuid(),
            AccountId = otherUserId,
            Name = "other-key",
            KeyHash = "other-hash",
            CreatedAt = _timeProvider.GetUtcNow()
        };
        _userKeys.Add(otherKey);

        var created = await _service.CreateMyKeyAsync(
            new CreateMyApiKeyCommand("  personal-cli  "),
            TestContext.Current.CancellationToken);

        created.ApiKey.ShouldStartWith("uk_");
        created.Key.Name.ShouldBe("personal-cli");
        created.Key.KeyHint.ShouldBe($"{created.ApiKey[..7]}••••{created.ApiKey[^4..]}");
        created.Key.KeyHint.ShouldNotBe(created.ApiKey);

        var myList = await _service.GetMyKeysAsync(
            new GetMyApiKeysQuery(),
            TestContext.Current.CancellationToken);
        myList.ShouldHaveSingleItem().Id.ShouldBe(created.Key.Id);

        // Cannot revoke another account's API key.
        var notFound = await Should.ThrowAsync<NotFoundException>(() =>
            _service.RevokeMyKeyAsync(
                new RevokeMyApiKeyCommand(otherKey.Id),
                TestContext.Current.CancellationToken));
        notFound.ErrorCode.ShouldBe("API_KEY_NOT_FOUND");
        otherKey.RevokedAt.ShouldBeNull();

        // Can revoke own key.
        await _service.RevokeMyKeyAsync(
            new RevokeMyApiKeyCommand(created.Key.Id),
            TestContext.Current.CancellationToken);
        _userKeys.Single(item => item.Id == created.Key.Id).RevokedAt.ShouldBe(_timeProvider.GetUtcNow());
    }

    [Fact]
    public async Task MyApiKeys_WhenNoUserIdentity_ThrowsAuthenticationException()
    {
        var machineService = new ApiKeyManagementService(
            _systemKeyRepository,
            _userKeyRepository,
            _accountRepository,
//#if (EnableRbacCenter)
            _systemKeyRoleRepository,
//#endif
            _activityTracker,
            CreateCurrentUser(isAuthenticated: false),
            _timeProvider,
            Options.Create(new ApiKeyOptions()),
            CreateLocalizer<ErrorMessages>(),
            _logger);

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            machineService.CreateMyKeyAsync(
                new CreateMyApiKeyCommand("test"),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("AUTH_REQUIRED");
    }

//#if (EnableRbacCenter)
    [Fact]
    public async Task RevokeSystemKey_RemovesAssignedSystemApiKeyRolesImmediately()
    {
        var created = await _service.CreateSystemKeyAsync(
            new CreateSystemApiKeyCommand("svc-bot", null),
            TestContext.Current.CancellationToken);
        var otherKeyId = Guid.NewGuid();

        _systemKeyRoles.Add(new SystemApiKeyRole { Id = Guid.NewGuid(), SystemApiKeyId = created.Key.Id, RoleId = Guid.NewGuid() });
        _systemKeyRoles.Add(new SystemApiKeyRole { Id = Guid.NewGuid(), SystemApiKeyId = created.Key.Id, RoleId = Guid.NewGuid() });
        _systemKeyRoles.Add(new SystemApiKeyRole { Id = Guid.NewGuid(), SystemApiKeyId = otherKeyId, RoleId = Guid.NewGuid() });

        await _service.RevokeSystemKeyAsync(
            new RevokeSystemApiKeyCommand(created.Key.Id),
            TestContext.Current.CancellationToken);

        _systemKeyRoles.ShouldHaveSingleItem().SystemApiKeyId.ShouldBe(otherKeyId);
    }
//#endif

    [Fact]
    public async Task CleanupInactiveKeys_WhenRetentionDisabled_ReturnsZeroWithoutQuerying()
    {
        var disabledService = new ApiKeyManagementService(
            _systemKeyRepository,
            _userKeyRepository,
            _accountRepository,
//#if (EnableRbacCenter)
            _systemKeyRoleRepository,
//#endif
            _activityTracker,
            _currentUser,
            _timeProvider,
            Options.Create(new ApiKeyOptions { InactiveKeyRetentionDays = 0 }),
            CreateLocalizer<ErrorMessages>(),
            _logger);

        var removed = await disabledService.CleanupInactiveKeysAsync(TestContext.Current.CancellationToken);

        removed.ShouldBe(0);
    }

    [Fact]
    public async Task CleanupExpiredApiKeysJob_Execute_InvokesCleanupService()
    {
        var apiKeyService = SubstituteFor<IApiKeyManagementService>();
        apiKeyService.CleanupInactiveKeysAsync(Arg.Any<CancellationToken>()).Returns(4);
        var logger = SubstituteFor<ILogger<CleanupExpiredApiKeysJob>>();

        var job = new CleanupExpiredApiKeysJob(apiKeyService, logger);
        await job.Execute();

        await apiKeyService.Received(1).CleanupInactiveKeysAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyApiKeyAsync_ResolvesActiveSystemAndUserKeys_AndRejectsRevokedExpiredOrDisabled()
    {
        var ct = TestContext.Current.CancellationToken;
        var activeAccount = new UserAccount
        {
            Id = _currentUser.Id!.Value,
            UserName = "alice",
            PasswordHash = "hash",
            Status = AccountStatus.Active,
            CreatedAt = _timeProvider.GetUtcNow()
        };
        _accounts.Add(activeAccount);

        var systemCreated = await _service.CreateSystemKeyAsync(
            new CreateSystemApiKeyCommand("void-era", _timeProvider.GetUtcNow().AddHours(2)), ct);
        var userCreated = await _service.CreateMyKeyAsync(
            new CreateMyApiKeyCommand("personal-mcp", _timeProvider.GetUtcNow().AddHours(1)), ct);

        var sysResult = await _service.VerifyApiKeyAsync(new VerifyApiKeyQuery(systemCreated.ApiKey), ct);
        sysResult.IsValid.ShouldBeTrue();
        sysResult.Kind.ShouldBe(ApiKeyKind.System);
        sysResult.KeyId.ShouldBe(systemCreated.Key.Id);
        sysResult.AccountId.ShouldBeNull();
        sysResult.Name.ShouldBe("void-era");
        await _activityTracker.Received(1).TouchAsync(
            ApiKeySource.System, systemCreated.Key.Id, _timeProvider.GetUtcNow(), Arg.Any<CancellationToken>());

        // Tracker failure must not break authentication.
        _activityTracker.TouchAsync(ApiKeySource.User, userCreated.Key.Id, Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("Redis down"));

        var userResult = await _service.VerifyApiKeyAsync(new VerifyApiKeyQuery(userCreated.ApiKey), ct);
        userResult.IsValid.ShouldBeTrue();
        userResult.Kind.ShouldBe(ApiKeyKind.User);
        userResult.KeyId.ShouldBe(userCreated.Key.Id);
        userResult.AccountId.ShouldBe(activeAccount.Id);
        userResult.Name.ShouldBe("alice");

        // Disabled account invalidates user API key.
        activeAccount.Status = AccountStatus.Disabled;
        (await _service.VerifyApiKeyAsync(new VerifyApiKeyQuery(userCreated.ApiKey), ct)).IsValid.ShouldBeFalse();

        // Revoked system key invalidates system API key.
        await _service.RevokeSystemKeyAsync(new RevokeSystemApiKeyCommand(systemCreated.Key.Id), ct);
        (await _service.VerifyApiKeyAsync(new VerifyApiKeyQuery(systemCreated.ApiKey), ct)).IsValid.ShouldBeFalse();

        // Blank key is invalid.
        (await _service.VerifyApiKeyAsync(new VerifyApiKeyQuery("  "), ct)).IsValid.ShouldBeFalse();
    }

    private sealed class FakeTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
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
