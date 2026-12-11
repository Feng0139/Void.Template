namespace Void.Message.Dto.OAuth;

public sealed record OAuthUserInfo(
    string Provider,
    string ProviderUserId,
    string? UserName,
    string? Email,
    string? DisplayName,
    string? AvatarUrl,
    OAuthTokenInfo? Token = null);
