using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Void.Core.DependencyInjection;
using Void.Core.Exceptions;
using Void.Core.Extensions;
using Void.Core.Options;
using Void.Core.Persistence.Entities.Account;
using Void.Core.Persistence.Repositories;
using Void.Core.Resources;
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;

namespace Void.Core.Services.Identity;

public interface ITokenService
{
    Task<AuthTokenDto> CreateTokensAsync(UserAccount account, CancellationToken cancellationToken = default);

    Task<AuthTokenDto> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task RevokeAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task RevokeAllAsync(Guid accountId, CancellationToken cancellationToken = default);

    string CreateOAuthAccessToken(
        string subject,
        string clientId,
        IReadOnlyList<string> scopes,
        TimeSpan lifetime,
        string? userName = null);

    string CreateIdToken(
        UserAccount account,
        string clientId,
        IReadOnlyList<string> scopes,
        DateTimeOffset authTime,
        TimeSpan lifetime,
        string? nonce = null);
}

public sealed class JwtTokenService(
    IOptions<JwtOptions> options,
    IRepository<UserAccount> accountRepository,
    IRepository<UserAccountRefreshToken> refreshTokenRepository,
    TimeProvider timeProvider,
    IStringLocalizer<ErrorMessages> localizer,
    ISigningKeyProvider? signingKeyProvider = null)
    : ITokenService, IScopedDependency
{
    public async Task<AuthTokenDto> CreateTokensAsync(UserAccount account, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var accessToken = CreateAccessToken(account, now);
        var refreshToken = CreateRefreshToken();

        await refreshTokenRepository.InsertAsync(
            new UserAccountRefreshToken
            {
                Id = Guid.NewGuid(),
                AccountId = account.Id,
                TokenHash = HashRefreshToken(refreshToken),
                ExpiresAt = now.AddDays(options.Value.RefreshExpireDays)
            },
            cancellationToken);

        return new AuthTokenDto(
            accessToken,
            refreshToken,
            now.AddMinutes(options.Value.ExpireMinutes));
    }

    public async Task<AuthTokenDto> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var tokenHash = HashRefreshToken(refreshToken);
        var now = timeProvider.GetUtcNow();

        // Atomically claim and revoke the refresh token so concurrent requests cannot rotate it twice.
        var revoked = await refreshTokenRepository
            .Query()
            .Where(item => item.TokenHash == tokenHash && item.RevokedAt == null && item.ExpiresAt > now)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RevokedAt, now),
                cancellationToken);

        if (revoked != 1)
            throw new AuthenticationException(localizer.GetError("INVALID_REFRESH_TOKEN"), "INVALID_REFRESH_TOKEN");

        var accountId = await refreshTokenRepository
            .QueryNoTracking()
            .Where(item => item.TokenHash == tokenHash)
            .Select(item => (Guid?)item.AccountId)
            .SingleOrDefaultAsync(cancellationToken);

        if (accountId is null)
            throw new AuthenticationException(localizer.GetError("INVALID_REFRESH_TOKEN"), "INVALID_REFRESH_TOKEN");

        var account = await accountRepository
            .QueryNoTracking()
            .SingleOrDefaultAsync(item => item.Id == accountId.Value, cancellationToken);

        if (account is null)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        if (account.Status != AccountStatus.Active)
            throw new AuthenticationException(localizer.GetError("ACCOUNT_DISABLED"), "ACCOUNT_DISABLED");

        return await CreateTokensAsync(account, cancellationToken);
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var tokenHash = HashRefreshToken(refreshToken);
        var now = timeProvider.GetUtcNow();

        await refreshTokenRepository
            .Query()
            .Where(item => item.TokenHash == tokenHash && item.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RevokedAt, now),
                cancellationToken);
    }

    public async Task RevokeAllAsync(Guid accountId, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();

        await refreshTokenRepository
            .Query()
            .Where(item => item.AccountId == accountId && item.RevokedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(item => item.RevokedAt, now),
                cancellationToken);
    }

    private string CreateAccessToken(UserAccount account, DateTimeOffset now)
    {
        var keyProvider = signingKeyProvider
            ?? throw new InvalidOperationException("JWT signing keys are only available when Jwt:Mode is 'Issuer'.");

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, account.Id.ToString()),
            new Claim(ClaimTypes.Name, account.UserName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        var credentials = new SigningCredentials(
            keyProvider.SecurityKey,
            keyProvider.Algorithm);

        var token = new JwtSecurityToken(
            issuer: options.Value.Issuer.TrimEnd('/'),
            audience: options.Value.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.AddMinutes(options.Value.ExpireMinutes).UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateOAuthAccessToken(
        string subject,
        string clientId,
        IReadOnlyList<string> scopes,
        TimeSpan lifetime,
        string? userName = null)
    {
        var keyProvider = signingKeyProvider
            ?? throw new InvalidOperationException("JWT signing keys are only available when Jwt:Mode is 'Issuer'.");

        var now = timeProvider.GetUtcNow();
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, subject),
            new(ClaimTypes.NameIdentifier, subject),
            new("client_id", clientId),
            new("azp", clientId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64)
        };

        if (!string.IsNullOrWhiteSpace(userName))
            claims.Add(new Claim(ClaimTypes.Name, userName));

        if (scopes.Count > 0)
            claims.Add(new Claim("scope", string.Join(' ', scopes)));

        var credentials = new SigningCredentials(keyProvider.SecurityKey, keyProvider.Algorithm);
        var token = new JwtSecurityToken(
            issuer: options.Value.Issuer.TrimEnd('/'),
            audience: options.Value.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.Add(lifetime).UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string CreateIdToken(
        UserAccount account,
        string clientId,
        IReadOnlyList<string> scopes,
        DateTimeOffset authTime,
        TimeSpan lifetime,
        string? nonce = null)
    {
        var keyProvider = signingKeyProvider
            ?? throw new InvalidOperationException("JWT signing keys are only available when Jwt:Mode is 'Issuer'.");

        var now = timeProvider.GetUtcNow();
        var scopeSet = new HashSet<string>(scopes, StringComparer.Ordinal);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, account.Id.ToString()),
            new(JwtRegisteredClaimNames.Iat, now.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new(JwtRegisteredClaimNames.AuthTime, authTime.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N"))
        };

        if (!string.IsNullOrWhiteSpace(nonce))
            claims.Add(new Claim(JwtRegisteredClaimNames.Nonce, nonce));

        if (scopeSet.Contains("profile"))
            claims.Add(new Claim("preferred_username", account.UserName));

        if (scopeSet.Contains("email") && !string.IsNullOrWhiteSpace(account.Email))
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Email, account.Email));
            claims.Add(new Claim("email_verified", (account.EmailVerifiedAt is not null).ToString().ToLowerInvariant(), ClaimValueTypes.Boolean));
        }

        var credentials = new SigningCredentials(keyProvider.SecurityKey, keyProvider.Algorithm);
        var token = new JwtSecurityToken(
            issuer: options.Value.Issuer.TrimEnd('/'),
            audience: clientId,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.Add(lifetime).UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static string CreateRefreshToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string HashRefreshToken(string refreshToken)
    {
        return Convert.ToBase64String(
            SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
    }
}