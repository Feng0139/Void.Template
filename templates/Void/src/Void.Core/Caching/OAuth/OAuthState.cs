using Void.Message.Enum.Identity;

namespace Void.Core.Caching.OAuth;

public sealed record OAuthState(
    string State,
    string Provider,
    OAuthFlow Flow,
    Guid? AccountId,
    string CodeVerifier,
    DateTimeOffset IssuedAt,
    DateTimeOffset ExpiresAt);
