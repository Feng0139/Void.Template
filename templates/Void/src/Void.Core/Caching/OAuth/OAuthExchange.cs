using Void.Message.Dto.Account;

namespace Void.Core.Caching.OAuth;

public sealed record OAuthExchange(
    string Code,
    AuthTokenDto Token,
    DateTimeOffset ExpiresAt);
