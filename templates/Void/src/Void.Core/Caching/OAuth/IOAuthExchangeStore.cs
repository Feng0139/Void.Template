using Void.Message.Dto.Account;

namespace Void.Core.Caching.OAuth;

public interface IOAuthExchangeStore
{
    string GenerateCode();

    Task StoreAsync(
        string code,
        AuthTokenDto token,
        CancellationToken cancellationToken = default);

    Task<string> CreateAsync(
        AuthTokenDto token,
        CancellationToken cancellationToken = default);

    Task<AuthTokenDto?> TakeAsync(
        string code,
        CancellationToken cancellationToken = default);
}
