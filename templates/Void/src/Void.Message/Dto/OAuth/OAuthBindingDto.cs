namespace Void.Message.Dto.OAuth;

public sealed record OAuthBindingDto(
    Guid Id,
    string Provider,
    string ProviderUserId,
    string? DisplayName,
    string? Email,
    string? Scope,
    bool HasAccessToken,
    bool HasRefreshToken,
    DateTimeOffset? AccessTokenExpiresAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt);
