using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Void.Core.Caching;
using Void.Core.Caching.OAuth;
using Void.Core.Cryptography;
using Void.Core.Cryptography.Encryption;
using Void.Core.Exceptions;
using Void.Core.Middlewares.UnitOfWork;
using Void.Core.Options;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Core.Services.OAuth;
using Void.Message.Commands.Account;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.Account;
using Void.Message.Dto.OAuth;
using Void.Message.Enum.Account;
using Void.Message.Enum.Identity;

namespace Void.UnitTest.Services.OAuth;

public sealed class OAuthClientServiceFixture : UnitTestBase
{
    private const string Key1 = "PLEASE_ENTER_32_CHAR_ENCRYPT_KEY";
    private const string Key2 = "QU5PVEhFUl8zMl9CWVRFX1JPVEFURURfU0VDUkVUXzE=";

    private readonly IOAuthProvider _provider = SubstituteFor<IOAuthProvider>();
    private readonly IOAuthStateStore _stateStore = SubstituteFor<IOAuthStateStore>();
    private readonly IOAuthRegistrationStore _registrationStore = SubstituteFor<IOAuthRegistrationStore>();
    private readonly IOAuthExchangeStore _exchangeStore = SubstituteFor<IOAuthExchangeStore>();
    private readonly IAccountService _accountService = SubstituteFor<IAccountService>();
    private readonly ITokenService _tokenService = SubstituteFor<ITokenService>();
    private readonly IDbSqlExecutor _dbSqlExecutor = SubstituteFor<IDbSqlExecutor>();
    private readonly IRepository<UserAccountOAuthBinding> _bindingRepository = SubstituteFor<IRepository<UserAccountOAuthBinding>>();
    private readonly IUnitOfWorkExecutionContext _uowContext = SubstituteFor<IUnitOfWorkExecutionContext>();
    private readonly ICurrentUser _currentUser = CreateCurrentUser();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly List<UserAccountOAuthBinding> _bindings = [];

    private SecretEncryptor _secretEncryptor;
    private OAuthClientService _service;

    public OAuthClientServiceFixture()
    {
        _provider.Name.Returns("bungie");
        _bindingRepository.Query().Returns(_ => new TestAsyncEnumerable<UserAccountOAuthBinding>(_bindings));
        _bindingRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserAccountOAuthBinding>(_bindings));
        _bindingRepository
            .InsertAsync(Arg.Any<UserAccountOAuthBinding>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _bindings.Add(call.Arg<UserAccountOAuthBinding>());
                return Task.CompletedTask;
            });
        _bindingRepository
            .AnyAsync(Arg.Any<Expression<Func<UserAccountOAuthBinding, bool>>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var predicate = call.Arg<Expression<Func<UserAccountOAuthBinding, bool>>>().Compile();
                return Task.FromResult(_bindings.Any(predicate));
            });

        _secretEncryptor = CreateEncryptor(
            new EncryptionKeyOptions { KeyId = "k1", Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName, Secret = Key1, IsActive = true });
        _service = CreateService(_secretEncryptor);
    }

    [Fact]
    public async Task BindAsync_StoresEncryptedTokensAndExtraData()
    {
        var expiresAt = _timeProvider.GetUtcNow().AddHours(1);
        var refreshExpiresAt = _timeProvider.GetUtcNow().AddDays(30);

        _stateStore.TakeAsync("state-1", Arg.Any<CancellationToken>()).Returns(
            new OAuthState("state-1", "bungie", OAuthFlow.Bind, DefaultUserId, "verifier", _timeProvider.GetUtcNow(), expiresAt));
        _provider.ExchangeCodeAsync(Arg.Any<OAuthCallbackContext>(), Arg.Any<CancellationToken>()).Returns(
            new OAuthUserInfo(
                "bungie",
                "ext-100",
                "guardian",
                "guardian@example.com",
                "Guardian#1234",
                null,
                new OAuthTokenInfo("plain-access-1", expiresAt, "plain-refresh-1", refreshExpiresAt, "read write", "{\"membershipId\":\"42\"}")));

        await _service.BindAsync(
            new OAuthBindCommand("bungie", "code-1", "state-1"),
            TestContext.Current.CancellationToken);

        var binding = _bindings.ShouldHaveSingleItem();
        binding.AccountId.ShouldBe(DefaultUserId);
        binding.ProviderUserId.ShouldBe("ext-100");
        binding.AccessToken.ShouldNotBeNullOrWhiteSpace();
        binding.AccessToken.ShouldNotContain("plain-access-1");
        binding.RefreshToken.ShouldNotBeNullOrWhiteSpace();
        binding.RefreshToken.ShouldNotContain("plain-refresh-1");
        binding.AccessTokenExpiresAt.ShouldBe(expiresAt);
        binding.RefreshTokenExpiresAt.ShouldBe(refreshExpiresAt);
        binding.Scope.ShouldBe("read write");
        binding.ExtraData.ShouldBe("{\"membershipId\":\"42\"}");

        _secretEncryptor.Decrypt(binding.AccessToken!, OAuthTokenPurposes.AccessToken).ShouldBe("plain-access-1");
        _secretEncryptor.Decrypt(binding.RefreshToken!, OAuthTokenPurposes.RefreshToken).ShouldBe("plain-refresh-1");
    }

    [Fact]
    public async Task CallbackAsync_ExistingBindingLogin_UpdatesAccessTokenAndPreservesRefreshTokenWhenOmitted()
    {
        var oldRefreshExpiresAt = _timeProvider.GetUtcNow().AddDays(20);
        var existing = new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            DisplayName = "OldName",
            AccessToken = _secretEncryptor.Encrypt("old-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = _timeProvider.GetUtcNow().AddMinutes(-10),
            RefreshToken = _secretEncryptor.Encrypt("keep-refresh", OAuthTokenPurposes.RefreshToken),
            RefreshTokenExpiresAt = oldRefreshExpiresAt
        };
        _bindings.Add(existing);

        var newAccessExpiresAt = _timeProvider.GetUtcNow().AddHours(2);
        _stateStore.TakeAsync("state-login", Arg.Any<CancellationToken>()).Returns(
            new OAuthState("state-login", "bungie", OAuthFlow.Login, null, "verifier", _timeProvider.GetUtcNow(), newAccessExpiresAt));
        _provider.ExchangeCodeAsync(Arg.Any<OAuthCallbackContext>(), Arg.Any<CancellationToken>()).Returns(
            new OAuthUserInfo(
                "bungie",
                "ext-100",
                "guardian",
                "new@example.com",
                "NewName",
                null,
                new OAuthTokenInfo("fresh-access", newAccessExpiresAt, RefreshToken: null, Scope: "openid")));
        _accountService.FindByIdAsync(DefaultUserId, Arg.Any<CancellationToken>()).Returns(
            new UserAccount { Id = DefaultUserId, UserName = "guardian", Status = AccountStatus.Active });
        _tokenService.CreateTokensAsync(Arg.Any<UserAccount>(), Arg.Any<CancellationToken>()).Returns(
            new AuthTokenDto("jwt", "rt", newAccessExpiresAt));
        _exchangeStore.GenerateCode().Returns("ex-code");

        var result = await _service.CallbackAsync(
            "bungie",
            new OAuthCallbackContext("code-2", "state-login", string.Empty, string.Empty),
            TestContext.Current.CancellationToken);

        result.RequiresRegistration.ShouldBeFalse();
        result.ExchangeCode.ShouldBe("ex-code");
        existing.DisplayName.ShouldBe("NewName");
        existing.Email.ShouldBe("new@example.com");
        existing.Scope.ShouldBe("openid");
        existing.AccessTokenExpiresAt.ShouldBe(newAccessExpiresAt);
        _secretEncryptor.Decrypt(existing.AccessToken!, OAuthTokenPurposes.AccessToken).ShouldBe("fresh-access");
        _secretEncryptor.Decrypt(existing.RefreshToken!, OAuthTokenPurposes.RefreshToken).ShouldBe("keep-refresh");
        existing.RefreshTokenExpiresAt.ShouldBe(oldRefreshExpiresAt);
    }

    [Fact]
    public async Task RegisterAsync_PersistsEncryptedTokensFromRegistrationTicket()
    {
        var expiresAt = _timeProvider.GetUtcNow().AddHours(1);
        var cacheManager = SubstituteFor<ICacheManager>();
        OAuthRegistration? cached = null;
        cacheManager
            .SetAsync(Arg.Any<string>(), Arg.Do<OAuthRegistration>(item => cached = item), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var realRegistrationStore = new OAuthRegistrationStore(cacheManager, _secretEncryptor, _timeProvider);
        var code = await realRegistrationStore.CreateAsync(
            new OAuthUserInfo(
                "bungie",
                "ext-new",
                "newbie",
                "newbie@example.com",
                "Newbie",
                null,
                new OAuthTokenInfo("reg-access", expiresAt, "reg-refresh", expiresAt.AddDays(30), "basic", "{\"k\":1}")),
            TestContext.Current.CancellationToken);

        cached.ShouldNotBeNull();
        cached.EncryptedAccessToken.ShouldNotBeNullOrWhiteSpace();
        cached.EncryptedAccessToken.ShouldNotContain("reg-access");
        cached.EncryptedRefreshToken.ShouldNotBeNullOrWhiteSpace();
        cached.EncryptedRefreshToken.ShouldNotContain("reg-refresh");

        _registrationStore.TakeAsync(code, Arg.Any<CancellationToken>()).Returns(cached);
        _accountService.RegisterAsync(Arg.Any<RegisterAccountCommand>(), Arg.Any<CancellationToken>()).Returns(
            new UserAccount { Id = DefaultUserId, UserName = "newbie", Email = "newbie@example.com" });

        await _service.RegisterAsync(
            new OAuthRegisterCommand(code, "newbie", "newbie@example.com"),
            TestContext.Current.CancellationToken);

        var binding = _bindings.ShouldHaveSingleItem();
        _secretEncryptor.Decrypt(binding.AccessToken!, OAuthTokenPurposes.AccessToken).ShouldBe("reg-access");
        _secretEncryptor.Decrypt(binding.RefreshToken!, OAuthTokenPurposes.RefreshToken).ShouldBe("reg-refresh");
        binding.Scope.ShouldBe("basic");
        binding.ExtraData.ShouldBe("{\"k\":1}");
    }

    [Fact]
    public async Task GetValidTokenAsync_WhenAccessTokenValid_ReturnsDecryptedWithoutRefreshOrLock()
    {
        var expiresAt = _timeProvider.GetUtcNow().AddHours(1);
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("valid-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = expiresAt,
            Scope = "read",
            ExtraData = "{\"m\":1}"
        });

        var token = await _service.GetValidTokenAsync(
            DefaultUserId, "bungie", cancellationToken: TestContext.Current.CancellationToken);

        token.AccountId.ShouldBe(DefaultUserId);
        token.Provider.ShouldBe("bungie");
        token.ProviderUserId.ShouldBe("ext-100");
        token.AccessToken.ShouldBe("valid-access");
        token.AccessTokenExpiresAt.ShouldBe(expiresAt);
        token.Scope.ShouldBe("read");
        token.ExtraData.ShouldBe("{\"m\":1}");

        await _provider.DidNotReceive().RefreshTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _dbSqlExecutor.DidNotReceive().ExecuteSqlAsync(Arg.Any<FormattableString>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetValidTokenAsync_WhenAccessTokenExpiringSoon_RefreshesAndPersistsNewEncryptedTokens()
    {
        var existing = new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("expiring-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = _timeProvider.GetUtcNow().AddMinutes(2),
            RefreshToken = _secretEncryptor.Encrypt("old-refresh", OAuthTokenPurposes.RefreshToken),
            RefreshTokenExpiresAt = _timeProvider.GetUtcNow().AddDays(10)
        };
        _bindings.Add(existing);

        var nextAccessExpiry = _timeProvider.GetUtcNow().AddHours(1);
        var nextRefreshExpiry = _timeProvider.GetUtcNow().AddDays(30);
        _provider.RefreshTokenAsync("old-refresh", Arg.Any<CancellationToken>()).Returns(
            new OAuthTokenInfo("rotated-access", nextAccessExpiry, "rotated-refresh", nextRefreshExpiry, "read write", "{\"v\":2}"));

        var token = await _service.GetValidTokenAsync(
            DefaultUserId, "bungie", cancellationToken: TestContext.Current.CancellationToken);

        token.AccessToken.ShouldBe("rotated-access");
        token.AccessTokenExpiresAt.ShouldBe(nextAccessExpiry);
        token.Scope.ShouldBe("read write");
        token.ExtraData.ShouldBe("{\"v\":2}");

        _secretEncryptor.Decrypt(existing.AccessToken!, OAuthTokenPurposes.AccessToken).ShouldBe("rotated-access");
        _secretEncryptor.Decrypt(existing.RefreshToken!, OAuthTokenPurposes.RefreshToken).ShouldBe("rotated-refresh");
        await _dbSqlExecutor.Received(1).ExecuteSqlAsync(Arg.Any<FormattableString>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetValidTokenAsync_WhenExpiredWithoutRefreshToken_ThrowsAuthenticationException()
    {
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("expired-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = _timeProvider.GetUtcNow().AddMinutes(-1)
        });

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.GetValidTokenAsync(DefaultUserId, "bungie", cancellationToken: TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("OAUTH_TOKEN_EXPIRED");
    }

    [Fact]
    public async Task GetValidTokenAsync_AfterKeyRotation_LazyReencryptsStoredTokens()
    {
        var binding = new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("still-valid-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = _timeProvider.GetUtcNow().AddHours(2),
            RefreshToken = _secretEncryptor.Encrypt("still-valid-refresh", OAuthTokenPurposes.RefreshToken)
        };
        _bindings.Add(binding);

        using var rotatedEncryptor = CreateEncryptor(
            new EncryptionKeyOptions { KeyId = "k1", Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName, Secret = Key1, IsActive = false },
            new EncryptionKeyOptions { KeyId = "k2", Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName, Secret = Key2, IsActive = true });
        var rotatedService = CreateService(rotatedEncryptor);

        var token = await rotatedService.GetValidTokenAsync(
            DefaultUserId, "bungie", cancellationToken: TestContext.Current.CancellationToken);

        token.AccessToken.ShouldBe("still-valid-access");
        binding.AccessToken!.ShouldStartWith("v1.k2.");
        binding.RefreshToken!.ShouldStartWith("v1.k2.");
        rotatedEncryptor.Decrypt(binding.AccessToken!, OAuthTokenPurposes.AccessToken).ShouldBe("still-valid-access");
        rotatedEncryptor.Decrypt(binding.RefreshToken!, OAuthTokenPurposes.RefreshToken).ShouldBe("still-valid-refresh");
    }

    [Fact]
    public async Task GetMyBindingsAsync_And_ResolveBindingAsync_ReturnExpectedMetadata()
    {
        var expiresAt = _timeProvider.GetUtcNow().AddHours(1);
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            DisplayName = "Guardian#1234",
            Email = "guardian@example.com",
            AccessToken = _secretEncryptor.Encrypt("secret-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = expiresAt,
            Scope = "read",
            ExtraData = "{\"membershipId\":\"42\"}",
            CreatedAt = _timeProvider.GetUtcNow()
        });

        var myBindings = await _service.GetMyBindingsAsync(TestContext.Current.CancellationToken);
        var myBinding = myBindings.ShouldHaveSingleItem();
        myBinding.Provider.ShouldBe("bungie");
        myBinding.HasAccessToken.ShouldBeTrue();
        myBinding.HasRefreshToken.ShouldBeFalse();
        myBinding.AccessTokenExpiresAt.ShouldBe(expiresAt);

        var identity = await _service.ResolveBindingAsync("BUNGIE", "ext-100", TestContext.Current.CancellationToken);
        identity.AccountId.ShouldBe(DefaultUserId);
        identity.ExtraData.ShouldBe("{\"membershipId\":\"42\"}");
    }

    [Fact]
    public async Task GetUserBindingAsync_ReturnsMetadataWithoutDecryptingOrRefreshingTokens()
    {
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            DisplayName = "Guardian#1234",
            Email = "guardian@example.com",
            AccessToken = "unreadable-expired-ciphertext",
            AccessTokenExpiresAt = _timeProvider.GetUtcNow().AddHours(-1),
            RefreshToken = "unreadable-refresh-ciphertext",
            RefreshTokenExpiresAt = _timeProvider.GetUtcNow().AddHours(-1),
            Scope = "ReadBasicUserProfile",
            ExtraData = "{\"membershipId\":\"42\"}"
        });

        var identity = await _service.GetUserBindingAsync(
            DefaultUserId, " BUNGIE ", TestContext.Current.CancellationToken);

        identity.AccountId.ShouldBe(DefaultUserId);
        identity.Provider.ShouldBe("bungie");
        identity.ProviderUserId.ShouldBe("ext-100");
        identity.DisplayName.ShouldBe("Guardian#1234");
        identity.Email.ShouldBe("guardian@example.com");
        identity.Scope.ShouldBe("ReadBasicUserProfile");
        identity.ExtraData.ShouldBe("{\"membershipId\":\"42\"}");
        await _provider.DidNotReceive().RefreshTokenAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetUserBindingAsync_WhenNotFound_ThrowsNotFoundException()
    {
        var exception = await Should.ThrowAsync<NotFoundException>(() =>
            _service.GetUserBindingAsync(DefaultUserId, "discord", TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("OAUTH_BINDING_NOT_FOUND");
    }

    [Fact]
    public async Task BindAsync_ReauthorizingSameAccountAndProviderUser_UpdatesExistingBindingTokens()
    {
        var existing = new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("old-access", OAuthTokenPurposes.AccessToken),
            RefreshToken = _secretEncryptor.Encrypt("old-refresh", OAuthTokenPurposes.RefreshToken)
        };
        _bindings.Add(existing);

        var nextExpiry = _timeProvider.GetUtcNow().AddHours(2);
        _stateStore.TakeAsync("state-rebind", Arg.Any<CancellationToken>()).Returns(
            new OAuthState("state-rebind", "bungie", OAuthFlow.Bind, DefaultUserId, "verifier", _timeProvider.GetUtcNow(), nextExpiry));
        _provider.ExchangeCodeAsync(Arg.Any<OAuthCallbackContext>(), Arg.Any<CancellationToken>()).Returns(
            new OAuthUserInfo(
                "bungie",
                "ext-100",
                "guardian",
                null,
                "UpdatedGuardian",
                null,
                new OAuthTokenInfo("rebound-access", nextExpiry, "rebound-refresh")));

        await _service.BindAsync(
            new OAuthBindCommand("bungie", "code-rebind", "state-rebind"),
            TestContext.Current.CancellationToken);

        _bindings.Count.ShouldBe(1);
        existing.DisplayName.ShouldBe("UpdatedGuardian");
        _secretEncryptor.Decrypt(existing.AccessToken!, OAuthTokenPurposes.AccessToken).ShouldBe("rebound-access");
        _secretEncryptor.Decrypt(existing.RefreshToken!, OAuthTokenPurposes.RefreshToken).ShouldBe("rebound-refresh");
    }

    [Fact]
    public async Task BindAsync_WhenProviderAccountOwnedByAnotherUser_ThrowsConflictException()
    {
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = Guid.NewGuid(),
            Provider = "bungie",
            ProviderUserId = "ext-taken"
        });

        var nextExpiry = _timeProvider.GetUtcNow().AddHours(1);
        _stateStore.TakeAsync("state-taken", Arg.Any<CancellationToken>()).Returns(
            new OAuthState("state-taken", "bungie", OAuthFlow.Bind, DefaultUserId, "verifier", _timeProvider.GetUtcNow(), nextExpiry));
        _provider.ExchangeCodeAsync(Arg.Any<OAuthCallbackContext>(), Arg.Any<CancellationToken>()).Returns(
            new OAuthUserInfo("bungie", "ext-taken", "other", null, "Other", null));

        var exception = await Should.ThrowAsync<ConflictException>(() =>
            _service.BindAsync(
                new OAuthBindCommand("bungie", "code-taken", "state-taken"),
                TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("OAUTH_ALREADY_BOUND");
    }

    [Fact]
    public async Task GetValidTokenAsync_WithinSkewWithoutRefreshToken_ReturnsUnexpiredAccessToken()
    {
        var expiresAt = _timeProvider.GetUtcNow().AddMinutes(2);
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("still-usable-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = expiresAt
        });

        var token = await _service.GetValidTokenAsync(
            DefaultUserId, "bungie", cancellationToken: TestContext.Current.CancellationToken);

        token.AccessToken.ShouldBe("still-usable-access");
        token.AccessTokenExpiresAt.ShouldBe(expiresAt);
    }

    [Fact]
    public async Task GetValidTokenAsync_WhenProviderDoesNotSupportRefreshAndTokenExpired_ThrowsUnsupported()
    {
        _bindings.Add(new UserAccountOAuthBinding
        {
            Id = Guid.NewGuid(),
            AccountId = DefaultUserId,
            Provider = "bungie",
            ProviderUserId = "ext-100",
            AccessToken = _secretEncryptor.Encrypt("expired-access", OAuthTokenPurposes.AccessToken),
            AccessTokenExpiresAt = _timeProvider.GetUtcNow().AddMinutes(-5),
            RefreshToken = _secretEncryptor.Encrypt("refresh-1", OAuthTokenPurposes.RefreshToken)
        });
        _provider.RefreshTokenAsync("refresh-1", Arg.Any<CancellationToken>())
            .Returns<OAuthTokenInfo>(_ => throw new NotSupportedException());

        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.GetValidTokenAsync(DefaultUserId, "bungie", cancellationToken: TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("OAUTH_TOKEN_REFRESH_UNSUPPORTED");
    }

    private OAuthClientService CreateService(ISecretEncryptor secretEncryptor)
    {
        var options = Options.Create(new OAuthOptions
        {
            Client = new OAuthClientOptions
            {
                RedirectUri = "https://localhost/oauth/callback",
                TokenRefreshSkewSeconds = 300
            }
        });

        return new OAuthClientService(
            [_provider],
            _stateStore,
            _registrationStore,
            _exchangeStore,
            _accountService,
            _tokenService,
            secretEncryptor,
            _dbSqlExecutor,
            _bindingRepository,
            _uowContext,
            _currentUser,
            _timeProvider,
            options,
            CreateLocalizer<ErrorMessages>());
    }

    private static SecretEncryptor CreateEncryptor(params EncryptionKeyOptions[] keys)
    {
        var options = Options.Create(new CryptoOptions
        {
            EncryptionKeys = [.. keys]
        });

        var registry = new AlgorithmRegistry<IEncryptionAlgorithm>(
            [new AesGcmEncryptionAlgorithm()]);

        return new SecretEncryptor(registry, options);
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
