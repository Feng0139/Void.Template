using Microsoft.IdentityModel.Tokens;
using Void.Core.Options;

namespace Void.Core.Cryptography.Signing;

public sealed record LoadedSigningKey(
    string KeyId,
    string Algorithm,
    SecurityKey SecurityKey,
    JsonWebKey? PublicJwk,
    bool IsActive,
    IDisposable? Resource);

public interface ISigningAlgorithmHandler : ICryptoAlgorithm
{
    LoadedSigningKey LoadKey(JwtSigningKeyOptions options);
}
