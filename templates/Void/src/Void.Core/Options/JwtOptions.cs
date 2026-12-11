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
    /// Symmetric secret. Used only when no RSA <see cref="PrivateKeyPem"/> is configured,
    /// in which case HS256 is used. Kept for simple deployments.
    /// </summary>
    public string? Secret { get; init; }

    /// <summary>RSA private key (PEM/PKCS#8). When set, RS256 is used (recommended for Issuer mode).</summary>
    public string? PrivateKeyPem { get; init; }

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

public enum JwtMode
{
    Issuer = 1,
    Validator = 2
}