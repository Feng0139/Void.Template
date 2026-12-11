namespace Void.Core.Services.OAuth;

public static class OAuthServerConstants
{
    public static class GrantTypes
    {
        public const string AuthorizationCode = "authorization_code";
        public const string RefreshToken = "refresh_token";
        public const string ClientCredentials = "client_credentials";

        public static readonly string[] All = [AuthorizationCode, RefreshToken, ClientCredentials];
    }

    public static class ResponseTypes
    {
        public const string Code = "code";
    }

    public static class CodeChallengeMethods
    {
        public const string S256 = "S256";
    }

    public static class Scopes
    {
        public const string OpenId = "openid";
        public const string Profile = "profile";
        public const string Email = "email";
        public const string OfflineAccess = "offline_access";
    }

    public static class TokenTypes
    {
        public const string Bearer = "Bearer";
    }

    public static class TokenEndpointAuthMethods
    {
        public const string None = "none";
        public const string ClientSecretBasic = "client_secret_basic";
        public const string ClientSecretPost = "client_secret_post";

        public static readonly string[] All = [ClientSecretBasic, ClientSecretPost, None];
    }

    public static class Errors
    {
        public const string InvalidRequest = "invalid_request";
        public const string InvalidClient = "invalid_client";
        public const string InvalidGrant = "invalid_grant";
        public const string UnauthorizedClient = "unauthorized_client";
        public const string UnsupportedGrantType = "unsupported_grant_type";
        public const string UnsupportedResponseType = "unsupported_response_type";
        public const string InvalidScope = "invalid_scope";
        public const string AccessDenied = "access_denied";
        public const string InvalidToken = "invalid_token";
        public const string InsufficientScope = "insufficient_scope";
        public const string InvalidRedirectUri = "invalid_redirect_uri";
        public const string InvalidClientMetadata = "invalid_client_metadata";
        public const string InvalidTarget = "invalid_target";
    }
}
