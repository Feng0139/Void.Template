namespace Void.Core.Options;

/// <summary>OAuth configuration. Bound from the "OAuth" section.</summary>
public sealed class OAuthOptions
{
//#if (EnableOAuthClient)
    /// <summary>External OAuth provider integration settings (this app acting as an OAuth client).</summary>
    public OAuthClientOptions Client { get; init; } = new();
//#endif
//#if (EnableOAuthServer)
    /// <summary>OAuth 2.1 / OIDC Authorization Server settings (this app acting as an identity provider).</summary>
    public OAuthServerOptions Server { get; init; } = new();
//#endif
}

//#if (EnableOAuthClient)
public sealed class OAuthClientOptions
{
    /// <summary>Redirect URI registered with external OAuth providers and used in authorize/callback flows.</summary>
    public string RedirectUri { get; init; } = string.Empty;

    /// <summary>Proactively refresh provider access tokens this many seconds before expiry.</summary>
    public int TokenRefreshSkewSeconds { get; init; } = 300;
}
//#endif

//#if (EnableOAuthServer)
public sealed class OAuthServerOptions
{
    public static readonly string[] DefaultSupportedScopes = ["openid", "profile", "email", "offline_access"];

    /// <summary>Frontend consent/authorization page URL that /oauth/authorize redirects to.</summary>
    public string AuthorizeUiUrl { get; init; } = string.Empty;

    /// <summary>Authorization code lifetime in seconds.</summary>
    public int AuthorizationCodeExpireSeconds { get; init; } = 180;

    /// <summary>Pending authorization request ticket lifetime in seconds.</summary>
    public int AuthorizeRequestExpireSeconds { get; init; } = 600;

    /// <summary>OAuth access token lifetime in minutes.</summary>
    public int AccessTokenExpireMinutes { get; init; } = 60;

    /// <summary>OIDC ID token lifetime in minutes.</summary>
    public int IdTokenExpireMinutes { get; init; } = 60;

    /// <summary>OAuth refresh token lifetime in days.</summary>
    public int RefreshTokenExpireDays { get; init; } = 30;

    /// <summary>
    /// Standard and custom scopes advertised in OIDC discovery.
    /// Left empty by default so ConfigurationBinder does not append onto pre-populated defaults;
    /// use <see cref="GetEffectiveSupportedScopes"/> at runtime.
    /// </summary>
    public string[] SupportedScopes { get; init; } = [];

    /// <summary>
    /// Optional allowlist of RFC 8707 <c>resource</c> indicator URIs accepted during authorization and token exchange.
    /// When empty, any valid absolute http(s) resource URI without a fragment is accepted.
    /// </summary>
    public string[] AllowedResources { get; init; } = [];

    /// <summary>OAuth 2.0 Dynamic Client Registration (RFC 7591) settings.</summary>
    public OAuthDynamicClientRegistrationOptions DynamicClientRegistration { get; init; } = new();

    public string[] GetEffectiveSupportedScopes() =>
        NormalizeOrDefault(SupportedScopes, DefaultSupportedScopes);

    internal static string[] NormalizeOrDefault(string[] configured, string[] fallback)
    {
        var source = configured.Length > 0 ? configured : fallback;
        return source
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .Select(item => item.Trim())
            .Distinct(StringComparer.Ordinal)
            .ToArray();
    }
}

public sealed class OAuthDynamicClientRegistrationOptions
{
    public static readonly string[] DefaultAllowedGrantTypes = ["authorization_code", "refresh_token"];
    public static readonly string[] DefaultAllowedTokenEndpointAuthMethods = ["none", "client_secret_post", "client_secret_basic"];
    public static readonly string[] DefaultAllowedCustomRedirectSchemes = ["cursor", "vscode", "vscode-insiders", "claude", "antigravity"];

    /// <summary>Whether the RFC 7591 dynamic client registration endpoint (/oauth/register) is enabled.</summary>
    public bool Enable { get; init; } = true;

    /// <summary>Grant types allowed for dynamically registered clients. client_credentials is never permitted.</summary>
    public string[] AllowedGrantTypes { get; init; } = [];

    /// <summary>
    /// Scopes allowed for dynamically registered clients.
    /// When empty, falls back to <see cref="OAuthServerOptions.GetEffectiveSupportedScopes"/>.
    /// </summary>
    public string[] AllowedScopes { get; init; } = [];

    /// <summary>Token endpoint authentication methods accepted during dynamic registration.</summary>
    public string[] AllowedTokenEndpointAuthMethods { get; init; } = [];

    /// <summary>Allow RFC 8252 loopback HTTP redirect URIs (127.0.0.1, ::1, localhost).</summary>
    public bool AllowLoopbackRedirectUris { get; init; } = true;

    /// <summary>Allow RFC 8252 dynamic port matching for registered loopback HTTP redirect URIs.</summary>
    public bool AllowLoopbackDynamicPorts { get; init; } = true;

    /// <summary>Allowed private-use custom URI schemes for native/desktop MCP clients.</summary>
    public string[] AllowedCustomRedirectSchemes { get; init; } = [];

    /// <summary>Maximum number of redirect URIs accepted per dynamic registration request.</summary>
    public int MaxRedirectUris { get; init; } = 10;

    /// <summary>Remove never-used dynamic clients older than this many days (0 disables).</summary>
    public int UnusedClientExpireDays { get; init; } = 7;

    /// <summary>Remove dynamic clients whose last token exchange is older than this many days (0 disables).</summary>
    public int InactiveClientExpireDays { get; init; } = 90;

    /// <summary>Maximum dynamic registration requests allowed per IP within the rate-limit window.</summary>
    public int RateLimitPermitLimit { get; init; } = 20;

    /// <summary>Fixed rate-limit window duration in seconds for /oauth/register.</summary>
    public int RateLimitWindowSeconds { get; init; } = 60;

    public string[] GetEffectiveAllowedGrantTypes() =>
        OAuthServerOptions.NormalizeOrDefault(AllowedGrantTypes, DefaultAllowedGrantTypes);

    public string[] GetEffectiveAllowedTokenEndpointAuthMethods() =>
        OAuthServerOptions.NormalizeOrDefault(AllowedTokenEndpointAuthMethods, DefaultAllowedTokenEndpointAuthMethods);

    public string[] GetEffectiveAllowedCustomRedirectSchemes() =>
        OAuthServerOptions.NormalizeOrDefault(AllowedCustomRedirectSchemes, DefaultAllowedCustomRedirectSchemes);

    public string[] GetEffectiveAllowedScopes(OAuthServerOptions serverOptions) =>
        OAuthServerOptions.NormalizeOrDefault(AllowedScopes, serverOptions.GetEffectiveSupportedScopes());
}
//#endif
