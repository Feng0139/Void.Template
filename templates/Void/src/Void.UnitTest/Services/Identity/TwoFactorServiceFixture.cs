using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;
using Void.Core.Cryptography;
using Void.Core.Cryptography.Encryption;
using Void.Core.Exceptions;
using Void.Core.Options;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Core.Services.Identity;
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;

namespace Void.UnitTest.Services.Identity;

public sealed class TwoFactorServiceFixture : UnitTestBase
{
    private const string RfcTestSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string RfcStep1Code = "287082";
    private const string Key1 = "PLEASE_ENTER_32_CHAR_ENCRYPT_KEY";
    private const string Key2 = "QU5PVEhFUl8zMl9CWVRFX1JPVEFURURfU0VDUkVUXzE=";

    private readonly IRepository<UserAccount> _accountRepository = SubstituteFor<IRepository<UserAccount>>();
    private readonly IRepository<UserAccountTwoFactor> _twoFactorRepository = SubstituteFor<IRepository<UserAccountTwoFactor>>();
    private readonly IRepository<UserAccountTwoFactorRecoveryCode> _recoveryCodeRepository = SubstituteFor<IRepository<UserAccountTwoFactorRecoveryCode>>();
    private readonly IPasswordHasher _passwordHasher = SubstituteFor<IPasswordHasher>();
    private readonly ITokenService _tokenService = SubstituteFor<ITokenService>();
    private readonly IDbSqlExecutor _dbSqlExecutor = SubstituteFor<IDbSqlExecutor>();
    private readonly ICurrentUser _currentUser = CreateCurrentUser(isTwoFactorEnabled: true, isTwoFactorAuthenticated: true);
    private readonly MutableTimeProvider _timeProvider = new(DateTimeOffset.FromUnixTimeSeconds(59));

    private readonly List<UserAccount> _accounts = [];
    private readonly List<UserAccountTwoFactor> _twoFactors = [];
    private readonly List<UserAccountTwoFactorRecoveryCode> _recoveryCodes = [];
    private readonly SecretEncryptor _encryptor;
    private readonly TotpService _totpService;
    private readonly TwoFactorService _service;

    public TwoFactorServiceFixture()
    {
        _accounts.Add(new UserAccount
        {
            Id = DefaultUserId,
            UserName = "alice",
            Email = "alice@example.com",
            PasswordHash = "stored-hash",
            Status = AccountStatus.Active
        });

        _passwordHasher.Verify("Password123!", "stored-hash").Returns(true);

        _accountRepository.Query().Returns(_ => new TestAsyncEnumerable<UserAccount>(_accounts));
        _accountRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserAccount>(_accounts));

        _twoFactorRepository.Query().Returns(_ => new TestAsyncEnumerable<UserAccountTwoFactor>(_twoFactors));
        _twoFactorRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserAccountTwoFactor>(_twoFactors));
        _twoFactorRepository
            .InsertAsync(Arg.Any<UserAccountTwoFactor>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _twoFactors.Add(call.Arg<UserAccountTwoFactor>());
                return Task.CompletedTask;
            });
        _twoFactorRepository
            .DeleteAsync(Arg.Any<UserAccountTwoFactor>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _twoFactors.Remove(call.Arg<UserAccountTwoFactor>());
                return Task.CompletedTask;
            });

        _recoveryCodeRepository.Query().Returns(_ => new TestAsyncEnumerable<UserAccountTwoFactorRecoveryCode>(_recoveryCodes));
        _recoveryCodeRepository.QueryNoTracking().Returns(_ => new TestAsyncEnumerable<UserAccountTwoFactorRecoveryCode>(_recoveryCodes));
        _recoveryCodeRepository
            .InsertManyAsync(Arg.Any<IEnumerable<UserAccountTwoFactorRecoveryCode>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                _recoveryCodes.AddRange(call.Arg<IEnumerable<UserAccountTwoFactorRecoveryCode>>());
                return Task.CompletedTask;
            });
        _recoveryCodeRepository
            .DeleteManyAsync(Arg.Any<IEnumerable<UserAccountTwoFactorRecoveryCode>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                foreach (var item in call.Arg<IEnumerable<UserAccountTwoFactorRecoveryCode>>().ToList())
                    _recoveryCodes.Remove(item);
                return Task.CompletedTask;
            });

        _encryptor = CreateEncryptor(
            new EncryptionKeyOptions { KeyId = "k1", Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName, Secret = Key1, IsActive = true });
        _totpService = new TotpService(
            _timeProvider,
            Options.Create(new TwoFactorOptions { AllowedTimeStepDrift = 1 }));

        _service = CreateService(_encryptor, _totpService);
    }

    [Fact]
    public async Task SetupAndEnable_EncryptsSecret_IssuesRecoveryCodes_AndRevokesExistingSessions()
    {
        var mockTotp = SubstituteFor<ITotpService>();
        mockTotp.GenerateSecret().Returns(RfcTestSecret);
        mockTotp.CreateOtpAuthUri("Void.Test", "alice", RfcTestSecret).Returns("otpauth://totp/test");
        long matched = 1;
        mockTotp.TryVerifyCode(RfcTestSecret, RfcStep1Code, out Arg.Any<long>())
            .Returns(call =>
            {
                call[2] = matched;
                return true;
            });

        var service = CreateService(_encryptor, mockTotp);

        var setup = await service.SetupAsync(
            new SetupTwoFactorCommand("Password123!"),
            TestContext.Current.CancellationToken);

        setup.ManualEntryKey.ShouldBe(RfcTestSecret);
        setup.OtpAuthUri.ShouldBe("otpauth://totp/test");
        var pending = _twoFactors.ShouldHaveSingleItem();
        pending.EnabledAt.ShouldBeNull();
        pending.Secret.ShouldStartWith("v1.k1.");
        pending.Secret.ShouldNotContain(RfcTestSecret);

        var enabled = await service.EnableAsync(
            new EnableTwoFactorCommand(RfcStep1Code),
            TestContext.Current.CancellationToken);

        enabled.RecoveryCodes.Count.ShouldBe(8);
        enabled.RecoveryCodes.Distinct().Count().ShouldBe(8);
        pending.EnabledAt.ShouldNotBeNull();
        pending.LastUsedTimeStep.ShouldBe(1);
        _recoveryCodes.Count.ShouldBe(8);
        _recoveryCodes.ShouldAllBe(code => code.UsedAt == null && !enabled.RecoveryCodes.Contains(code.CodeHash));
        await _tokenService.Received(1).RevokeAllAsync(DefaultUserId, Arg.Any<CancellationToken>());

        var status = await service.GetStatusAsync(TestContext.Current.CancellationToken);
        status.IsEnabled.ShouldBeTrue();
        status.RecoveryCodesRemaining.ShouldBe(8);
    }

    [Fact]
    public async Task EnableAsync_WhenSetupExpired_ThrowsConflictException()
    {
        _twoFactors.Add(new UserAccountTwoFactor
        {
            AccountId = DefaultUserId,
            Secret = _encryptor.Encrypt(RfcTestSecret, TwoFactorPurposes.TotpSecret),
            SetupAt = _timeProvider.GetUtcNow().AddMinutes(-15),
            EnabledAt = null
        });

        var exception = await Should.ThrowAsync<ConflictException>(() =>
            _service.EnableAsync(new EnableTwoFactorCommand(RfcStep1Code), TestContext.Current.CancellationToken));

        exception.ErrorCode.ShouldBe("TWO_FACTOR_SETUP_EXPIRED");
    }

    [Fact]
    public async Task VerifyForLoginAsync_RejectsMissingCode_PreventsTotpReplay_AndConsumesRecoveryCodeOnce()
    {
        var recoveryCodes = await EnableWithRealTotpAsync();

        // Missing code is rejected.
        var missing = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.VerifyForLoginAsync(DefaultUserId, null, TestContext.Current.CancellationToken));
        missing.ErrorCode.ShouldBe("TWO_FACTOR_CODE_REQUIRED");

        // Replaying the same time step used during EnableAsync (step 1) must be rejected.
        var replay = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.VerifyForLoginAsync(DefaultUserId, RfcStep1Code, TestContext.Current.CancellationToken));
        replay.ErrorCode.ShouldBe("INVALID_TWO_FACTOR_CODE");

        // Recovery code works case-insensitively and without dashes, but only once.
        var rawRecovery = recoveryCodes[0].Replace("-", "").ToLowerInvariant();
        var verified = await _service.VerifyForLoginAsync(DefaultUserId, rawRecovery, TestContext.Current.CancellationToken);
        verified.ShouldBeTrue();

        var reused = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.VerifyForLoginAsync(DefaultUserId, recoveryCodes[0], TestContext.Current.CancellationToken));
        reused.ErrorCode.ShouldBe("INVALID_TWO_FACTOR_CODE");
    }

    [Fact]
    public async Task VerifyStepUpAsync_IssuesTwoFactorAuthenticatedTokens_AndLazyReencryptsRotatedSecret()
    {
        _twoFactors.Add(new UserAccountTwoFactor
        {
            AccountId = DefaultUserId,
            Secret = _encryptor.Encrypt(RfcTestSecret, TwoFactorPurposes.TotpSecret),
            SetupAt = _timeProvider.GetUtcNow().AddMinutes(-5),
            EnabledAt = _timeProvider.GetUtcNow().AddMinutes(-4),
            LastUsedTimeStep = null
        });

        using var rotatedEncryptor = CreateEncryptor(
            new EncryptionKeyOptions { KeyId = "k1", Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName, Secret = Key1, IsActive = false },
            new EncryptionKeyOptions { KeyId = "k2", Algorithm = AesGcmEncryptionAlgorithm.AlgorithmName, Secret = Key2, IsActive = true });
        var rotatedService = CreateService(rotatedEncryptor, _totpService);

        var expectedTokens = new AuthTokenDto("mfa-jwt", "mfa-rt", _timeProvider.GetUtcNow().AddHours(1));
        _tokenService.CreateTokensAsync(Arg.Any<UserAccount>(), true, Arg.Any<CancellationToken>())
            .Returns(expectedTokens);

        var tokens = await rotatedService.VerifyStepUpAsync(
            new VerifyTwoFactorCommand(RfcStep1Code),
            TestContext.Current.CancellationToken);

        tokens.ShouldBe(expectedTokens);
        _twoFactors[0].Secret.ShouldStartWith("v1.k2.");
        _twoFactors[0].LastUsedTimeStep.ShouldBe(1);
    }

    [Fact]
    public async Task DisableAsync_RemovesTwoFactorAndRecoveryCodes_AndRevokesSessions()
    {
        var recoveryCodes = await EnableWithRealTotpAsync();
        _tokenService.ClearReceivedCalls();

        await _service.DisableAsync(
            new DisableTwoFactorCommand("Password123!", recoveryCodes[0]),
            TestContext.Current.CancellationToken);

        _twoFactors.ShouldBeEmpty();
        _recoveryCodes.ShouldBeEmpty();
        await _tokenService.Received(1).RevokeAllAsync(DefaultUserId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegenerateRecoveryCodesAsync_ReplacesAllExistingCodes()
    {
        var initialCodes = await EnableWithRealTotpAsync();

        var regenerated = await _service.RegenerateRecoveryCodesAsync(
            new RegenerateTwoFactorRecoveryCodesCommand("Password123!", initialCodes[0]),
            TestContext.Current.CancellationToken);

        regenerated.RecoveryCodes.Count.ShouldBe(8);
        _recoveryCodes.Count.ShouldBe(8);
        _recoveryCodes.ShouldAllBe(item => item.UsedAt == null);

        // Old unused recovery code must no longer work.
        var exception = await Should.ThrowAsync<AuthenticationException>(() =>
            _service.VerifyForLoginAsync(DefaultUserId, initialCodes[1], TestContext.Current.CancellationToken));
        exception.ErrorCode.ShouldBe("INVALID_TWO_FACTOR_CODE");
    }

    private async Task<IReadOnlyList<string>> EnableWithRealTotpAsync()
    {
        _twoFactors.Add(new UserAccountTwoFactor
        {
            AccountId = DefaultUserId,
            Secret = _encryptor.Encrypt(RfcTestSecret, TwoFactorPurposes.TotpSecret),
            SetupAt = _timeProvider.GetUtcNow(),
            EnabledAt = null
        });

        var result = await _service.EnableAsync(
            new EnableTwoFactorCommand(RfcStep1Code),
            TestContext.Current.CancellationToken);

        return result.RecoveryCodes;
    }

    private TwoFactorService CreateService(ISecretEncryptor encryptor, ITotpService totpService)
    {
        return new TwoFactorService(
            _accountRepository,
            _twoFactorRepository,
            _recoveryCodeRepository,
            totpService,
            encryptor,
            _passwordHasher,
            _tokenService,
            _dbSqlExecutor,
            _currentUser,
            _timeProvider,
            Options.Create(new TwoFactorOptions
            {
                Issuer = "Void.Test",
                SetupExpireMinutes = 10,
                AllowedTimeStepDrift = 1,
                RecoveryCodeCount = 8
            }),
            Options.Create(new JwtOptions { Issuer = "Void.Test" }),
            CreateLocalizer<ErrorMessages>());
    }

    private static SecretEncryptor CreateEncryptor(params EncryptionKeyOptions[] keys)
    {
        var options = Options.Create(new CryptoOptions { EncryptionKeys = [.. keys] });
        var registry = new AlgorithmRegistry<IEncryptionAlgorithm>([new AesGcmEncryptionAlgorithm()]);
        return new SecretEncryptor(registry, options);
    }

    private sealed class MutableTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;

        public override DateTimeOffset GetUtcNow() => UtcNow;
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
