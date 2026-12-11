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
}
//#endif

//#if (EnableOAuthServer)
public sealed class OAuthServerOptions
{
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

    /// <summary>Standard and custom scopes advertised in OIDC discovery.</summary>
    public string[] SupportedScopes { get; init; } = ["openid", "profile", "email", "offline_access"];
}
//#endif
