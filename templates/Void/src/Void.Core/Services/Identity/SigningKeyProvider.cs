using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Void.Core.Cryptography;
using Void.Core.Cryptography.Signing;
using Void.Core.Options;

namespace Void.Core.Services.Identity;

/// <summary>
/// Provides the active signing key (Issuer mode), historical verification keys for zero-downtime
/// key/algorithm rollover, and public JWK material for the JWKS endpoint.
/// Validator mode does not need signing keys — keys come from the IdP via OIDC discovery.
/// </summary>
public interface ISigningKeyProvider
{
    /// <summary>Active key used for signing newly issued tokens.</summary>
    SecurityKey SecurityKey { get; }

    /// <summary>Active algorithm used for signing newly issued tokens.</summary>
    string Algorithm { get; }

    /// <summary>
    /// Public JWK set for the JWKS endpoint across all asymmetric keys (active and verify-only).
    /// Empty when only symmetric keys are configured (symmetric secrets must never be published).
    /// </summary>
    IReadOnlyList<JsonWebKey> PublicKeys { get; }

    /// <summary>All keys currently accepted for validating tokens (active and verify-only).</summary>
    IReadOnlyList<SecurityKey> ValidationKeys { get; }

    /// <summary>Distinct JWS algorithms allowed across the configured signing key ring.</summary>
    IReadOnlyList<string> ValidAlgorithms { get; }

    /// <summary>
    /// Resolves candidate validation keys bound to the token's <paramref name="algorithm"/> and
    /// optional <paramref name="kid"/>, preventing cross-algorithm confusion attacks.
    /// </summary>
    IReadOnlyList<SecurityKey> ResolveValidationKeys(string? kid, string? algorithm);
}

public sealed class SigningKeyProvider : ISigningKeyProvider, IDisposable
{
    private readonly List<LoadedSigningKey> _keys = [];

    public SigningKeyProvider(
        IOptions<JwtOptions> options,
        IAlgorithmRegistry<ISigningAlgorithmHandler> algorithmRegistry,
        ILogger<SigningKeyProvider>? logger = null)
    {
        try
        {
            var keyConfigs = options.Value.SigningKeys;
            if (keyConfigs.Count == 0)
                throw new InvalidOperationException(
                    "Jwt:SigningKeys must contain at least one signing key when Jwt:Mode is 'Issuer'.");

            var activeCount = keyConfigs.Count(key => key.IsActive);
            if (activeCount != 1)
                throw new InvalidOperationException(
                    $"Jwt:SigningKeys must contain exactly one active signing key (IsActive = true), but found {activeCount}.");

            var seenKeyIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var keyConfig in keyConfigs)
            {
                var handler = algorithmRegistry.Resolve(keyConfig.Algorithm);
                var loaded = handler.LoadKey(keyConfig);

                if (!seenKeyIds.Add(loaded.KeyId))
                {
                    loaded.Resource?.Dispose();
                    throw new InvalidOperationException(
                        $"Duplicate JWT signing KeyId '{loaded.KeyId}' in Jwt:SigningKeys.");
                }

                _keys.Add(loaded);
            }

            var active = _keys.Single(key => key.IsActive);

            if (active.PublicJwk is null)
            {
                logger?.LogWarning(
                    "Active JWT signing key '{KeyId}' uses symmetric algorithm '{Algorithm}'. " +
                    "Symmetric keys are never published in JWKS, so external Validator services will not be able to validate tokens signed with it.",
                    active.KeyId,
                    active.Algorithm);
            }

            SecurityKey = active.SecurityKey;
            Algorithm = active.Algorithm;
            PublicKeys = _keys
                .OrderByDescending(key => key.IsActive)
                .Where(key => key.PublicJwk is not null)
                .Select(key => key.PublicJwk!)
                .ToArray();
            ValidationKeys = _keys
                .OrderByDescending(key => key.IsActive)
                .Select(key => key.SecurityKey)
                .ToArray();
            ValidAlgorithms = _keys
                .OrderByDescending(key => key.IsActive)
                .Select(key => key.Algorithm)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public SecurityKey SecurityKey { get; }

    public string Algorithm { get; }

    public IReadOnlyList<JsonWebKey> PublicKeys { get; }

    public IReadOnlyList<SecurityKey> ValidationKeys { get; }

    public IReadOnlyList<string> ValidAlgorithms { get; }

    public IReadOnlyList<SecurityKey> ResolveValidationKeys(string? kid, string? algorithm)
    {
        if (string.IsNullOrWhiteSpace(algorithm))
            return [];

        if (!string.IsNullOrWhiteSpace(kid))
        {
            return _keys
                .Where(key => string.Equals(key.KeyId, kid, StringComparison.Ordinal)
                              && string.Equals(key.Algorithm, algorithm, StringComparison.Ordinal))
                .Select(key => key.SecurityKey)
                .ToArray();
        }

        return _keys
            .Where(key => string.Equals(key.Algorithm, algorithm, StringComparison.Ordinal))
            .Select(key => key.SecurityKey)
            .ToArray();
    }

    public void Dispose()
    {
        foreach (var key in _keys)
            key.Resource?.Dispose();

        _keys.Clear();
    }
}
