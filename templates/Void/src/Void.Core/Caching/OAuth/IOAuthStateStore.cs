using Void.Message.Enum.Identity;

namespace Void.Core.Caching.OAuth;

public interface IOAuthStateStore
{
    Task<OAuthState> CreateAsync(
        string provider,
        OAuthFlow flow,
        Guid? accountId,
        string codeVerifier,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default);

    Task<OAuthState?> TakeAsync(
        string state,
        CancellationToken cancellationToken = default);
}
