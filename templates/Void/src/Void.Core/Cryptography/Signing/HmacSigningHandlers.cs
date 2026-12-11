using System.Text;
using Microsoft.IdentityModel.Tokens;
using Void.Core.Options;

namespace Void.Core.Cryptography.Signing;

public sealed class HmacSha256SigningHandler : ISigningAlgorithmHandler
{
    public string AlgorithmId => SecurityAlgorithms.HmacSha256;

    public LoadedSigningKey LoadKey(JwtSigningKeyOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Secret) || options.Secret.Length < 32)
            throw new InvalidOperationException(
                "HS256 signing key requires a Secret with at least 32 characters.");

        var keyId = string.IsNullOrWhiteSpace(options.KeyId) ? "symmetric" : options.KeyId.Trim();
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Secret)) { KeyId = keyId };

        return new LoadedSigningKey(keyId, AlgorithmId, securityKey, null, options.IsActive, null);
    }
}
