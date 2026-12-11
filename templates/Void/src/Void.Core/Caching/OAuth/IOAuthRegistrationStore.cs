using Void.Message.Dto.OAuth;

namespace Void.Core.Caching.OAuth;

public interface IOAuthRegistrationStore
{
    Task<string> CreateAsync(
        OAuthUserInfo userInfo,
        CancellationToken cancellationToken = default);

    Task<OAuthRegistration?> TakeAsync(
        string code,
        CancellationToken cancellationToken = default);

    Task RestoreAsync(
        OAuthRegistration registration,
        CancellationToken cancellationToken = default);
}
