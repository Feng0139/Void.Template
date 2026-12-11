namespace Void.Message.Dto.OAuthServer;

public sealed record OAuthUserConsentDto(
    string ClientId,
    string ClientName,
    IReadOnlyList<string> Scopes,
    DateTimeOffset GrantedAt,
    DateTimeOffset? ExpiresAt);
