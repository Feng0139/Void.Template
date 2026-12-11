using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Void.Core.Options;

namespace Void.Core.Services.Identity;

/// <summary>
/// Provides the key material used to sign (Issuer mode) and to expose JWKS (public key).
/// Validator mode does not need signing keys — keys come from the IdP via OIDC discovery.
/// </summary>
public interface ISigningKeyProvider
{
    /// <summary>Key used for signing / symmetric validation.</summary>
    SecurityKey SecurityKey { get; }

    /// <summary>Algorithm used for signing.</summary>
    string Algorithm { get; }

    /// <summary>
    /// Public JWK set for the JWKS endpoint. Empty for symmetric keys
    /// (symmetric secrets must never be published).
    /// </summary>
    IReadOnlyList<JsonWebKey> PublicKeys { get; }
}

public sealed class SigningKeyProvider : ISigningKeyProvider, IDisposable
{
    private readonly RSA? _rsa;

    public SigningKeyProvider(IOptions<JwtOptions> options, ILogger<SigningKeyProvider>? logger = null)
    {
        if (!string.IsNullOrWhiteSpace(options.Value.PrivateKeyPem))
        {
            _rsa = RSA.Create();
            _rsa.ImportFromPem(options.Value.PrivateKeyPem.AsSpan());

            var key = new RsaSecurityKey(_rsa)
            {
                KeyId = ComputeKeyId(_rsa)
            };

            var publicParameters = _rsa.ExportParameters(includePrivateParameters: false);
            var publicJwk = new JsonWebKey
            {
                Kty = JsonWebAlgorithmsKeyTypes.RSA,
                Use = JsonWebKeyUseNames.Sig,
                Kid = key.KeyId,
                Alg = SecurityAlgorithms.RsaSha256,
                N = Base64UrlEncoder.Encode(publicParameters.Modulus ?? []),
                E = Base64UrlEncoder.Encode(publicParameters.Exponent ?? [])
            };

            SecurityKey = key;
            Algorithm = SecurityAlgorithms.RsaSha256;
            PublicKeys = [publicJwk];
            return;
        }

        if (string.IsNullOrWhiteSpace(options.Value.Secret) || options.Value.Secret.Length < 32)
            throw new InvalidOperationException(
                "Jwt:Secret must be configured with at least 32 characters when no Jwt:PrivateKeyPem is set.");

        logger?.LogWarning(
            "JWT signing is falling back to symmetric HS256 because Jwt:PrivateKeyPem is not configured. " +
            "The JWKS endpoint will be empty, so external resource servers (Validator mode) will NOT be able to " +
            "validate tokens issued by this service. Configure Jwt:PrivateKeyPem (RSA) to enable cross-service validation.");

        SecurityKey = new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(options.Value.Secret))
        {
            KeyId = "symmetric"
        };
        Algorithm = SecurityAlgorithms.HmacSha256;
        PublicKeys = [];
    }

    public SecurityKey SecurityKey { get; }

    public string Algorithm { get; }

    public IReadOnlyList<JsonWebKey> PublicKeys { get; }

    public void Dispose() => _rsa?.Dispose();

    private static string ComputeKeyId(RSA rsa)
    {
        var parameter = rsa.ExportParameters(false);
        return Base64UrlEncoder.Encode(SHA256.HashData([.. parameter.Modulus ?? []]))[..16];
    }
}
