namespace Void.Core.Caching.OAuth;

public sealed record OAuthRegistration(
    string Code,
    string Provider,
    string ProviderUserId,
    string? UserName,
    string? Email,
    string? DisplayName,
    DateTimeOffset ExpiresAt);
