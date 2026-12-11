namespace Void.Core.Caching.OAuthServer;

public sealed record OAuthAuthorizeRequest(
    string RequestId,
    string ClientId,
    string RedirectUri,
    IReadOnlyList<string> Scopes,
    string? State,
    string? CodeChallenge,
    string? CodeChallengeMethod,
    string? Nonce,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt,
    string? Resource = null);
