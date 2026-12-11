namespace Void.Message.Dto.OAuth;

public sealed record OAuthProviderTokenDto(
    Guid AccountId,
    string Provider,
    string ProviderUserId,
    string AccessToken,
    DateTimeOffset? AccessTokenExpiresAt,
    string? Scope,
    string? ExtraData);
