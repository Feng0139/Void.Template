namespace Void.Core.Caching.OAuthServer;

public sealed record OAuthAuthorizationCode(
    string Code,
    string ClientId,
    Guid AccountId,
    string RedirectUri,
    IReadOnlyList<string> Scopes,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string? Nonce,
    DateTimeOffset AuthTime,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string? Resource = null);
