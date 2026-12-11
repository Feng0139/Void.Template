namespace Void.Message.Dto.Account;

public sealed record AuthTokenDto(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt);
