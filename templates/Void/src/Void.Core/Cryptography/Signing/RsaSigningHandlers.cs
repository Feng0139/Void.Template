using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using Void.Core.Options;

namespace Void.Core.Cryptography.Signing;

public sealed class RsaSha256SigningHandler : ISigningAlgorithmHandler
{
    public string AlgorithmId => SecurityAlgorithms.RsaSha256;

    public LoadedSigningKey LoadKey(JwtSigningKeyOptions options)
    {
        var rawPem = options.PrivateKeyPem;
        if (string.IsNullOrWhiteSpace(rawPem) && !string.IsNullOrWhiteSpace(options.PrivateKeyPath))
        {
            var path = options.PrivateKeyPath.Trim();
            if (!File.Exists(path))
                throw new InvalidOperationException($"RSA signing key file was not found at '{path}'.");

            rawPem = File.ReadAllText(path);
        }

        if (string.IsNullOrWhiteSpace(rawPem))
            throw new InvalidOperationException("RSA signing key requires a non-empty PrivateKeyPem or PrivateKeyPath.");

        var pem = rawPem
            .Replace("\\r\\n", "\n", StringComparison.Ordinal)
            .Replace("\\n", "\n", StringComparison.Ordinal);

        var rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem.AsSpan());
            var publicParameters = rsa.ExportParameters(includePrivateParameters: false);

            var keyId = string.IsNullOrWhiteSpace(options.KeyId)
                ? Base64UrlEncoder.Encode(SHA256.HashData(publicParameters.Modulus ?? []))[..16]
                : options.KeyId.Trim();

            var securityKey = new RsaSecurityKey(rsa) { KeyId = keyId };
            var publicJwk = new JsonWebKey
            {
                Kty = JsonWebAlgorithmsKeyTypes.RSA,
                Use = JsonWebKeyUseNames.Sig,
                Kid = keyId,
                Alg = AlgorithmId,
                N = Base64UrlEncoder.Encode(publicParameters.Modulus ?? []),
                E = Base64UrlEncoder.Encode(publicParameters.Exponent ?? [])
            };

            return new LoadedSigningKey(keyId, AlgorithmId, securityKey, publicJwk, options.IsActive, rsa);
        }
        catch
        {
            rsa.Dispose();
            throw;
        }
    }
}
