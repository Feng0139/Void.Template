namespace Void.Core.Options;

/// <summary>
/// JWT configuration. The same application can act either as the central
/// identity provider (issues tokens) or as a resource server (validates only),
/// selected by <see cref="Mode"/>.
/// </summary>
public sealed class JwtOptions
{
    /// <summary>"Issuer" (issues &amp; validates) or "Validator" (validates only).</summary>
    public JwtMode Mode { get; init; } = JwtMode.Issuer;

    /// <summary>Token issuer (<c>iss</c>). In Validator mode this should match the IdP's authority.</summary>
    public string Issuer { get; init; } = string.Empty;

    /// <summary>Token audience (<c>aud</c>) this application expects / issues for.</summary>
    public string Audience { get; init; } = string.Empty;

    /// <summary>
    /// Signing key ring for token issuance and zero-downtime key/algorithm rotation (Issuer mode).
    /// Must contain at least one key and exactly one entry with <see cref="JwtSigningKeyOptions.IsActive"/> = true;
    /// inactive entries remain accepted for validation and published in JWKS (for asymmetric keys).
    /// </summary>
    public List<JwtSigningKeyOptions> SigningKeys { get; init; } = [];

    /// <summary>Access token lifetime in minutes.</summary>
    public int ExpireMinutes { get; init; } = 60;

    /// <summary>Refresh token lifetime in days.</summary>
    public int RefreshExpireDays { get; init; } = 30;

    /// <summary>
    /// Validator mode only: the IdP authority base URL used for OIDC discovery
    /// (<c>{Authority}/.well-known/openid-configuration</c>) to fetch signing keys (JWKS).
    /// </summary>
    public string? Authority { get; init; }

    /// <summary>Validator mode only: require HTTPS for OIDC metadata retrieval.</summary>
    public bool RequireHttpsMetadata { get; init; } = true;

    public bool IsIssuer => Mode == JwtMode.Issuer;

    public bool IsValidator => Mode == JwtMode.Validator;
}

public sealed class JwtSigningKeyOptions
{
    /// <summary>Optional key identifier (<c>kid</c>). Derived from public key material when omitted.</summary>
    public string? KeyId { get; init; }

    /// <summary>JWS signing algorithm, e.g. <c>RS256</c>, <c>ES256</c>, or <c>HS256</c>.</summary>
    public string Algorithm { get; init; } = string.Empty;

    /// <summary>PEM/PKCS#8 private key material for asymmetric algorithms (<c>RS256</c>, <c>ES256</c>).</summary>
    public string? PrivateKeyPem { get; init; }

    /// <summary>Path to a PEM/PKCS#8 private key file for asymmetric algorithms (<c>RS256</c>, <c>ES256</c>). Used when <see cref="PrivateKeyPem"/> is empty.</summary>
    public string? PrivateKeyPath { get; init; }

    /// <summary>Symmetric secret (at least 32 characters) for <c>HS256</c>.</summary>
    public string? Secret { get; init; }

    /// <summary>True for the single key currently used to sign newly issued tokens.</summary>
    public bool IsActive { get; init; }
}

public enum JwtMode
{
    Issuer = 1,
    Validator = 2
}
