namespace Void.Message.Dto.OAuth;

public sealed record OAuthTokenInfo(
    string AccessToken,
    DateTimeOffset? AccessTokenExpiresAt = null,
    string? RefreshToken = null,
    DateTimeOffset? RefreshTokenExpiresAt = null,
    string? Scope = null,
    string? ExtraData = null);
