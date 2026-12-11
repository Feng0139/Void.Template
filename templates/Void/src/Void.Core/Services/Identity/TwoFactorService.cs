using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Void.Core.Cryptography.Encryption;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Persistence.Db;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.Account;
using Void.Message.Dto.TwoFactor;
using Void.Message.Enum.Account;

namespace Void.Core.Services.Identity;

public interface ITwoFactorService
{
    Task<TwoFactorStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<TwoFactorSetupDto> SetupAsync(SetupTwoFactorCommand command, CancellationToken cancellationToken = default);

    Task<TwoFactorRecoveryCodesDto> EnableAsync(
        EnableTwoFactorCommand command, CancellationToken cancellationToken = default);

    Task DisableAsync(DisableTwoFactorCommand command, CancellationToken cancellationToken = default);

    Task<TwoFactorRecoveryCodesDto> RegenerateRecoveryCodesAsync(
        RegenerateTwoFactorRecoveryCodesCommand command, CancellationToken cancellationToken = default);

    Task<AuthTokenDto> VerifyStepUpAsync(VerifyTwoFactorCommand command, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies two-factor code during password login.
    /// Returns <c>false</c> if two-factor authentication is not enabled on the account,
    /// <c>true</c> if enabled and verification succeeded, or throws <see cref="AuthenticationException"/> on failure.
    /// </summary>
    Task<bool> VerifyForLoginAsync(Guid accountId, string? code, CancellationToken cancellationToken = default);

    Task<bool> IsEnabledAsync(Guid accountId, CancellationToken cancellationToken = default);
}

public sealed class TwoFactorService(
    IRepository<UserAccount> accountRepository,
    IRepository<UserAccountTwoFactor> twoFactorRepository,
    IRepository<UserAccountTwoFactorRecoveryCode> recoveryCodeRepository,
    ITotpService totpService,
    ISecretEncryptor secretEncryptor,
    IPasswordHasher passwordHasher,
    ITokenService tokenService,
    IDbSqlExecutor dbSqlExecutor,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    IOptions<TwoFactorOptions> twoFactorOptions,
    IOptions<JwtOptions> jwtOptions,
    IStringLocalizer<ErrorMessages> localizer)
    : ITwoFactorService, IScopedDependency
{
    private const string RecoveryCodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public async Task<TwoFactorStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();

        var twoFactor = await twoFactorRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.AccountId == accountId, cancellationToken);

        if (twoFactor?.EnabledAt is null)
            return new TwoFactorStatusDto(false, null, 0);

        var remaining = await recoveryCodeRepository
            .QueryNoTracking()
            .CountAsync(item => item.AccountId == accountId && item.UsedAt == null, cancellationToken);

        return new TwoFactorStatusDto(true, twoFactor.EnabledAt, remaining);
    }

    public async Task<TwoFactorSetupDto> SetupAsync(
        SetupTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var account = await LoadActiveAccountAsync(accountId, cancellationToken);
        VerifyCurrentPassword(command.Password, account);

        await AcquireAccountLockAsync(accountId, cancellationToken);

        var existing = await twoFactorRepository
            .Query()
            .SingleOrDefaultAsync(item => item.AccountId == accountId, cancellationToken);

        if (existing?.EnabledAt is not null)
            throw new ConflictException(
                localizer.GetError("TWO_FACTOR_ALREADY_ENABLED"), "TWO_FACTOR_ALREADY_ENABLED");

        var now = timeProvider.GetUtcNow();
        var secret = totpService.GenerateSecret();
        var encryptedSecret = secretEncryptor.Encrypt(secret, TwoFactorPurposes.TotpSecret);

        if (existing is null)
        {
            await twoFactorRepository.InsertAsync(
                new UserAccountTwoFactor
                {
                    AccountId = accountId,
                    Secret = encryptedSecret,
                    SetupAt = now,
                    EnabledAt = null,
                    LastUsedTimeStep = null
                },
                cancellationToken);
        }
        else
        {
            existing.Secret = encryptedSecret;
            existing.SetupAt = now;
            existing.LastUsedTimeStep = null;
        }

        var issuer = ResolveIssuer();
        var otpAuthUri = totpService.CreateOtpAuthUri(issuer, account.UserName, secret);
        var expiresAt = now.AddMinutes(Math.Max(1, twoFactorOptions.Value.SetupExpireMinutes));

        return new TwoFactorSetupDto(secret, otpAuthUri, expiresAt);
    }

    public async Task<TwoFactorRecoveryCodesDto> EnableAsync(
        EnableTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        await LoadActiveAccountAsync(accountId, cancellationToken);
        await AcquireAccountLockAsync(accountId, cancellationToken);

        var twoFactor = await twoFactorRepository
            .Query()
            .SingleOrDefaultAsync(item => item.AccountId == accountId, cancellationToken)
            ?? throw new ConflictException(
                localizer.GetError("TWO_FACTOR_SETUP_REQUIRED"), "TWO_FACTOR_SETUP_REQUIRED");

        if (twoFactor.EnabledAt is not null)
            throw new ConflictException(
                localizer.GetError("TWO_FACTOR_ALREADY_ENABLED"), "TWO_FACTOR_ALREADY_ENABLED");

        var now = timeProvider.GetUtcNow();
        var expiresAt = twoFactor.SetupAt.AddMinutes(Math.Max(1, twoFactorOptions.Value.SetupExpireMinutes));
        if (now > expiresAt)
            throw new ConflictException(
                localizer.GetError("TWO_FACTOR_SETUP_EXPIRED"), "TWO_FACTOR_SETUP_EXPIRED");

        var plainSecret = DecryptAndReencryptSecretIfNeeded(twoFactor);
        if (!totpService.TryVerifyCode(plainSecret, command.Code, out var matchedStep))
            throw new AuthenticationException(
                localizer.GetError("INVALID_TWO_FACTOR_CODE"), "INVALID_TWO_FACTOR_CODE");

        twoFactor.EnabledAt = now;
        twoFactor.LastUsedTimeStep = matchedStep;

        var recoveryCodes = await ReplaceRecoveryCodesAsync(accountId, now, cancellationToken);
        await tokenService.RevokeAllAsync(accountId, cancellationToken);

        return new TwoFactorRecoveryCodesDto(recoveryCodes);
    }

    public async Task DisableAsync(DisableTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var account = await LoadActiveAccountAsync(accountId, cancellationToken);
        VerifyCurrentPassword(command.Password, account);

        await AcquireAccountLockAsync(accountId, cancellationToken);

        var twoFactor = await RequireEnabledTwoFactorAsync(accountId, cancellationToken);
        await VerifyTotpOrRecoveryCodeAsync(twoFactor, command.Code, cancellationToken);

        await DeleteRecoveryCodesAsync(accountId, cancellationToken);
        await twoFactorRepository.DeleteAsync(twoFactor, cancellationToken);
        await tokenService.RevokeAllAsync(accountId, cancellationToken);
    }

    public async Task<TwoFactorRecoveryCodesDto> RegenerateRecoveryCodesAsync(
        RegenerateTwoFactorRecoveryCodesCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var account = await LoadActiveAccountAsync(accountId, cancellationToken);
        VerifyCurrentPassword(command.Password, account);

        await AcquireAccountLockAsync(accountId, cancellationToken);

        var twoFactor = await RequireEnabledTwoFactorAsync(accountId, cancellationToken);
        await VerifyTotpOrRecoveryCodeAsync(twoFactor, command.Code, cancellationToken);

        var recoveryCodes = await ReplaceRecoveryCodesAsync(accountId, timeProvider.GetUtcNow(), cancellationToken);
        return new TwoFactorRecoveryCodesDto(recoveryCodes);
    }

    public async Task<AuthTokenDto> VerifyStepUpAsync(
        VerifyTwoFactorCommand command, CancellationToken cancellationToken = default)
    {
        var accountId = RequireCurrentUserId();
        var account = await LoadActiveAccountAsync(accountId, cancellationToken);

        await AcquireAccountLockAsync(accountId, cancellationToken);

        var twoFactor = await RequireEnabledTwoFactorAsync(accountId, cancellationToken);
        await VerifyTotpOrRecoveryCodeAsync(twoFactor, command.Code, cancellationToken);

        return await tokenService.CreateTokensAsync(account, twoFactorAuthenticated: true, cancellationToken);
    }

    public async Task<bool> VerifyForLoginAsync(
        Guid accountId, string? code, CancellationToken cancellationToken = default)
    {
        var enabled = await IsEnabledAsync(accountId, cancellationToken);
        if (!enabled)
            return false;

        if (string.IsNullOrWhiteSpace(code))
            throw new AuthenticationException(
                localizer.GetError("TWO_FACTOR_CODE_REQUIRED"), "TWO_FACTOR_CODE_REQUIRED");

        await AcquireAccountLockAsync(accountId, cancellationToken);

        var twoFactor = await twoFactorRepository
            .Query()
            .SingleOrDefaultAsync(item => item.AccountId == accountId, cancellationToken);

        if (twoFactor?.EnabledAt is null)
            return false;

        await VerifyTotpOrRecoveryCodeAsync(twoFactor, code, cancellationToken);
        return true;
    }

    public Task<bool> IsEnabledAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        return twoFactorRepository
            .QueryNoTracking()
            .AnyAsync(item => item.AccountId == accountId && item.EnabledAt != null, cancellationToken);
    }

    private Guid RequireCurrentUserId()
    {
        return currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");
    }

    private async Task<UserAccount> LoadActiveAccountAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var account = await accountRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == accountId, cancellationToken)
            ?? throw new AuthenticationException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        if (account.Status != AccountStatus.Active)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

        return account;
    }

    private void VerifyCurrentPassword(string password, UserAccount account)
    {
        if (!passwordHasher.Verify(password, account.PasswordHash))
            throw new AuthenticationException(localizer.GetError("INVALID_PASSWORD"), "INVALID_PASSWORD");
    }

    private async Task<UserAccountTwoFactor> RequireEnabledTwoFactorAsync(
        Guid accountId, CancellationToken cancellationToken)
    {
        var twoFactor = await twoFactorRepository
            .Query()
            .SingleOrDefaultAsync(item => item.AccountId == accountId, cancellationToken);

        if (twoFactor?.EnabledAt is null)
            throw new ConflictException(
                localizer.GetError("TWO_FACTOR_NOT_ENABLED"), "TWO_FACTOR_NOT_ENABLED");

        return twoFactor;
    }

    private async Task VerifyTotpOrRecoveryCodeAsync(
        UserAccountTwoFactor twoFactor, string code, CancellationToken cancellationToken)
    {
        var plainSecret = DecryptAndReencryptSecretIfNeeded(twoFactor);
        if (totpService.TryVerifyCode(plainSecret, code, out var matchedStep))
        {
            if (twoFactor.LastUsedTimeStep.HasValue && matchedStep <= twoFactor.LastUsedTimeStep.Value)
                throw new AuthenticationException(
                    localizer.GetError("INVALID_TWO_FACTOR_CODE"), "INVALID_TWO_FACTOR_CODE");

            twoFactor.LastUsedTimeStep = matchedStep;
            return;
        }

        var normalizedRecoveryCode = NormalizeRecoveryCode(code);
        if (normalizedRecoveryCode is not null)
        {
            var codeHash = HashRecoveryCode(twoFactor.AccountId, normalizedRecoveryCode);
            var recovery = await recoveryCodeRepository
                .Query()
                .SingleOrDefaultAsync(
                    item => item.AccountId == twoFactor.AccountId
                            && item.CodeHash == codeHash
                            && item.UsedAt == null,
                    cancellationToken);

            if (recovery is not null)
            {
                recovery.UsedAt = timeProvider.GetUtcNow();
                return;
            }
        }

        throw new AuthenticationException(
            localizer.GetError("INVALID_TWO_FACTOR_CODE"), "INVALID_TWO_FACTOR_CODE");
    }

    private string DecryptAndReencryptSecretIfNeeded(UserAccountTwoFactor twoFactor)
    {
        var plainSecret = secretEncryptor.Decrypt(twoFactor.Secret, TwoFactorPurposes.TotpSecret);
        if (secretEncryptor.NeedsReencrypt(twoFactor.Secret))
            twoFactor.Secret = secretEncryptor.Encrypt(plainSecret, TwoFactorPurposes.TotpSecret);

        return plainSecret;
    }

    private async Task<IReadOnlyList<string>> ReplaceRecoveryCodesAsync(
        Guid accountId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        await DeleteRecoveryCodesAsync(accountId, cancellationToken);

        var count = Math.Clamp(twoFactorOptions.Value.RecoveryCodeCount, 1, 32);
        var plainCodes = new List<string>(count);
        var seenHashes = new HashSet<string>(StringComparer.Ordinal);
        var entities = new List<UserAccountTwoFactorRecoveryCode>(count);

        while (plainCodes.Count < count)
        {
            var code = GenerateRecoveryCode();
            var hash = HashRecoveryCode(accountId, NormalizeRecoveryCode(code)!);
            if (!seenHashes.Add(hash))
                continue;

            plainCodes.Add(code);
            entities.Add(new UserAccountTwoFactorRecoveryCode
            {
                Id = Guid.NewGuid(),
                AccountId = accountId,
                CodeHash = hash,
                UsedAt = null,
                CreatedAt = now
            });
        }

        await recoveryCodeRepository.InsertManyAsync(entities, cancellationToken);
        return plainCodes;
    }

    private async Task DeleteRecoveryCodesAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var existing = await recoveryCodeRepository
            .Query()
            .Where(item => item.AccountId == accountId)
            .ToListAsync(cancellationToken);

        if (existing.Count > 0)
            await recoveryCodeRepository.DeleteManyAsync(existing, cancellationToken);
    }

    private Task AcquireAccountLockAsync(Guid accountId, CancellationToken cancellationToken)
    {
        var lockKey = $"two_factor:{accountId:D}";
        return dbSqlExecutor.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtext({lockKey}))",
            cancellationToken);
    }

    private string ResolveIssuer()
    {
        if (!string.IsNullOrWhiteSpace(twoFactorOptions.Value.Issuer))
            return twoFactorOptions.Value.Issuer.Trim();

        if (!string.IsNullOrWhiteSpace(jwtOptions.Value.Issuer))
            return jwtOptions.Value.Issuer.Trim();

        return "Void";
    }

    private static string GenerateRecoveryCode()
    {
        Span<char> chars = stackalloc char[14];
        var index = 0;

        for (var group = 0; group < 3; group++)
        {
            if (group > 0)
                chars[index++] = '-';

            for (var position = 0; position < 4; position++)
                chars[index++] = RecoveryCodeAlphabet[RandomNumberGenerator.GetInt32(RecoveryCodeAlphabet.Length)];
        }

        return new string(chars);
    }

    private static string? NormalizeRecoveryCode(string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
            return null;

        var builder = new StringBuilder(rawCode.Length);
        foreach (var character in rawCode)
        {
            if (character is '-' or ' ')
                continue;

            if (!char.IsAsciiLetterOrDigit(character))
                return null;

            builder.Append(char.ToUpperInvariant(character));
        }

        return builder.Length >= 8 ? builder.ToString() : null;
    }

    private static string HashRecoveryCode(Guid accountId, string normalizedCode)
    {
        var payload = Encoding.UTF8.GetBytes($"{accountId:N}:{normalizedCode}");
        return Convert.ToBase64String(SHA256.HashData(payload));
    }
}
