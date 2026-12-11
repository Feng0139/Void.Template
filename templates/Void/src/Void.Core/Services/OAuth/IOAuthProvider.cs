using Void.Message.Dto.OAuth;

namespace Void.Core.Services.OAuth;

public interface IOAuthProvider
{
    string Name { get; }

    Task<OAuthAuthorizationResult> BuildAuthorizationAsync(
        OAuthAuthorizationContext context,
        CancellationToken cancellationToken = default);

    Task<OAuthUserInfo> ExchangeCodeAsync(
        OAuthCallbackContext context,
        CancellationToken cancellationToken = default);
}
