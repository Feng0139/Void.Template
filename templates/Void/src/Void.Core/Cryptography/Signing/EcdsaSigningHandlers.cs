using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using Void.Core.Options;

namespace Void.Core.Cryptography.Signing;

public sealed class EcdsaSha256SigningHandler : ISigningAlgorithmHandler
{
    public string AlgorithmId => SecurityAlgorithms.EcdsaSha256;

    public LoadedSigningKey LoadKey(JwtSigningKeyOptions options)
    {
        var rawPem = options.PrivateKeyPem;
        if (string.IsNullOrWhiteSpace(rawPem) && !string.IsNullOrWhiteSpace(options.PrivateKeyPath))
        {
            var path = options.PrivateKeyPath.Trim();
            if (!File.Exists(path))
                throw new InvalidOperationException($"ECDSA signing key file was not found at '{path}'.");

            rawPem = File.ReadAllText(path);
        }

        if (string.IsNullOrWhiteSpace(rawPem))
            throw new InvalidOperationException("ECDSA signing key requires a non-empty PrivateKeyPem or PrivateKeyPath.");

        var pem = rawPem
            .Replace("\\r\\n", "\n", StringComparison.Ordinal)
            .Replace("\\n", "\n", StringComparison.Ordinal);

        var ecdsa = ECDsa.Create();
        try
        {
            ecdsa.ImportFromPem(pem.AsSpan());
            if (ecdsa.KeySize != 256)
                throw new InvalidOperationException(
                    $"ES256 requires a P-256 (256-bit) ECDSA key, but got {ecdsa.KeySize}-bit key.");

            var publicParameters = ecdsa.ExportParameters(includePrivateParameters: false);
            var x = publicParameters.Q.X ?? [];
            var y = publicParameters.Q.Y ?? [];

            var keyId = string.IsNullOrWhiteSpace(options.KeyId)
                ? Base64UrlEncoder.Encode(SHA256.HashData([.. x, .. y]))[..16]
                : options.KeyId.Trim();

            var securityKey = new ECDsaSecurityKey(ecdsa) { KeyId = keyId };
            var publicJwk = new JsonWebKey
            {
                Kty = JsonWebAlgorithmsKeyTypes.EllipticCurve,
                Use = JsonWebKeyUseNames.Sig,
                Kid = keyId,
                Alg = AlgorithmId,
                Crv = JsonWebKeyECTypes.P256,
                X = Base64UrlEncoder.Encode(x),
                Y = Base64UrlEncoder.Encode(y)
            };

            return new LoadedSigningKey(keyId, AlgorithmId, securityKey, publicJwk, options.IsActive, ecdsa);
        }
        catch
        {
            ecdsa.Dispose();
            throw;
        }
    }
}
