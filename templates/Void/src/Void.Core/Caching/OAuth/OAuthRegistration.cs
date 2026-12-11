namespace Void.Core.Caching.OAuth;

public sealed record OAuthRegistration(
    string Code,
    string Provider,
    string ProviderUserId,
    string? UserName,
    string? Email,
    string? DisplayName,
    DateTimeOffset ExpiresAt,
    string? EncryptedAccessToken = null,
    DateTimeOffset? AccessTokenExpiresAt = null,
    string? EncryptedRefreshToken = null,
    DateTimeOffset? RefreshTokenExpiresAt = null,
    string? Scope = null,
    string? ExtraData = null);
