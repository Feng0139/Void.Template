using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Void.Api.OpenApi;
using Void.Core.Options;
using Void.Core.Services.Identity;
//#if (EnableOAuthServer)
using Void.Core.Services.OAuth;
//#endif

namespace Void.Api.Controllers;

/// <summary>
/// Exposes OIDC discovery and JWKS so that resource servers (and any OIDC client)
/// can discover endpoints and validate tokens issued by this application when running in Issuer mode.
/// Only mapped when <c>Jwt:Mode = "Issuer"</c>.
/// </summary>
[ApiController]
[AllowAnonymous]
[OpenApiTagOrder(4)]
public sealed class JwksController(
    IOptions<JwtOptions> options,
//#if (EnableOAuthServer)
    IOptions<OAuthOptions> oauthOptions,
//#endif
    ISigningKeyProvider signingKeyProvider)
    : ControllerBase
{
    [HttpGet("/.well-known/openid-configuration")]
    public ActionResult OpenIdConfiguration()
    {
        var issuer = options.Value.Issuer.TrimEnd('/');
        var baseUrl = $"{Request.Scheme}://{Request.Host}{Request.PathBase}".TrimEnd('/');

        return Ok(new
        {
            issuer,
//#if (EnableOAuthServer)
            authorization_endpoint = $"{baseUrl}/oauth/authorize",
            token_endpoint = $"{baseUrl}/oauth/token",
            userinfo_endpoint = $"{baseUrl}/oauth/userinfo",
            revocation_endpoint = $"{baseUrl}/oauth/revoke",
            response_types_supported = new[] { OAuthServerConstants.ResponseTypes.Code },
            subject_types_supported = new[] { "public" },
            grant_types_supported = OAuthServerConstants.GrantTypes.All,
            scopes_supported = oauthOptions.Value.Server.SupportedScopes,
            token_endpoint_auth_methods_supported = new[] { "client_secret_basic", "client_secret_post", "none" },
            code_challenge_methods_supported = new[] { OAuthServerConstants.CodeChallengeMethods.S256 },
            claims_supported = new[]
            {
                "sub", "iss", "aud", "exp", "iat", "auth_time", "nonce",
                "preferred_username", "email", "email_verified"
            },
//#endif
            jwks_uri = $"{baseUrl}/.well-known/jwks.json",
            id_token_signing_alg_values_supported = new[] { signingKeyProvider.Algorithm }
        });
    }

    [HttpGet("/.well-known/jwks.json")]
    public ActionResult Jwks()
    {
        var keys = signingKeyProvider.PublicKeys.Select(key => new
        {
            kty = key.Kty,
            use = key.Use,
            kid = key.Kid,
            alg = key.Alg,
            n = key.N,
            e = key.E
        });

        return Ok(new { keys });
    }
}
