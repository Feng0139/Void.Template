using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Void.Api.Authentication.Jwt;
using Void.Api.OpenApi;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;
using Void.Message.Responses;

namespace Void.Api.Controllers;

/// <summary>
/// OAuth 2.1 / OIDC Authorization Server endpoints.
/// Protocol endpoints (/oauth/*) follow RFC 6749 / OIDC Core response shapes directly;
/// SPA interaction endpoints (/api/oauth/*) use standard VoidResponse envelopes.
/// Only mapped when <c>Jwt:Mode = "Issuer"</c>.
/// </summary>
[ApiController]
[TokenIssuingEndpoint]
[OpenApiTagOrder(5)]
public sealed class OAuthServerController(IMediator mediator) : ControllerBase
{
    public const string DynamicClientRegistrationRateLimitPolicy = "OAuthDynamicClientRegistration";

    [HttpPost("/oauth/register")]
    [AllowAnonymous]
    [EnableRateLimiting(DynamicClientRegistrationRateLimitPolicy)]
    [Consumes("application/json")]
    public async Task<ActionResult<OAuthClientRegistrationResponse>> Register(
        [FromBody] OAuthClientRegistrationRequest? request,
        CancellationToken cancellationToken)
    {
        var payload = request ?? new OAuthClientRegistrationRequest();
        var response = await mediator.Send(
            new RegisterDynamicOAuthClientCommand(
                payload.ClientName,
                payload.RedirectUris,
                payload.GrantTypes,
                payload.ResponseTypes,
                payload.TokenEndpointAuthMethod,
                payload.Scope,
                payload.ClientUri,
                payload.LogoUri),
            cancellationToken);

        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";

        return StatusCode(StatusCodes.Status201Created, response);
    }

    [HttpGet("/oauth/authorize")]
    [AllowAnonymous]
    public async Task<IActionResult> Authorize(
        [FromQuery(Name = "client_id")] string? clientId,
        [FromQuery(Name = "redirect_uri")] string? redirectUri,
        [FromQuery(Name = "response_type")] string? responseType,
        [FromQuery(Name = "scope")] string? scope,
        [FromQuery(Name = "state")] string? state,
        [FromQuery(Name = "code_challenge")] string? codeChallenge,
        [FromQuery(Name = "code_challenge_method")] string? codeChallengeMethod,
        [FromQuery(Name = "nonce")] string? nonce,
        [FromQuery(Name = "resource")] string? resource,
        CancellationToken cancellationToken)
    {
        var redirectUrl = await mediator.Send(
            new OAuthInitiateAuthorizeCommand(
                clientId,
                redirectUri,
                responseType,
                scope,
                state,
                codeChallenge,
                codeChallengeMethod,
                nonce,
                resource),
            cancellationToken);

        return Redirect(redirectUrl);
    }

    [HttpPost("/oauth/token")]
    [AllowAnonymous]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<ActionResult<OAuthTokenResponse>> Token(
        [FromForm(Name = "grant_type")] string? grantType,
        [FromForm(Name = "client_id")] string? clientId,
        [FromForm(Name = "client_secret")] string? clientSecret,
        [FromForm(Name = "code")] string? code,
        [FromForm(Name = "redirect_uri")] string? redirectUri,
        [FromForm(Name = "code_verifier")] string? codeVerifier,
        [FromForm(Name = "refresh_token")] string? refreshToken,
        [FromForm(Name = "scope")] string? scope,
        [FromForm(Name = "resource")] string? resource,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new OAuthTokenExchangeCommand(
                grantType,
                clientId,
                clientSecret,
                code,
                redirectUri,
                codeVerifier,
                refreshToken,
                scope,
                Request.Headers.Authorization.FirstOrDefault(),
                resource),
            cancellationToken);

        Response.Headers.CacheControl = "no-store";
        Response.Headers.Pragma = "no-cache";

        return Ok(response);
    }

    [HttpPost("/oauth/revoke")]
    [AllowAnonymous]
    [Consumes("application/x-www-form-urlencoded")]
    public async Task<IActionResult> Revoke(
        [FromForm(Name = "client_id")] string? clientId,
        [FromForm(Name = "client_secret")] string? clientSecret,
        [FromForm(Name = "token")] string? token,
        CancellationToken cancellationToken)
    {
        await mediator.Send(
            new OAuthTokenRevokeCommand(
                clientId,
                clientSecret,
                token,
                Request.Headers.Authorization.FirstOrDefault()),
            cancellationToken);

        return Ok();
    }

    [HttpGet("/oauth/userinfo")]
    [Authorize]
    public async Task<ActionResult<OAuthUserInfoResponse>> UserInfo(CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetOAuthUserInfoQuery(), cancellationToken);

        return Ok(response);
    }

    [HttpGet("/api/oauth/authorize/context")]
    [Authorize]
    public async Task<ActionResult<VoidResponse<OAuthAuthorizeContextDto>>> GetAuthorizeContext(
        [FromQuery(Name = "request_id")] string requestId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetOAuthAuthorizeContextQuery(requestId), cancellationToken);

        return Ok(response);
    }

    [HttpPost("/api/oauth/authorize/approve")]
    [Authorize]
    public async Task<ActionResult<VoidResponse<OAuthAuthorizeDecisionResultDto>>> ApproveAuthorize(
        [FromBody] ApproveOAuthAuthorizeCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("/api/oauth/authorize/deny")]
    [Authorize]
    public async Task<ActionResult<VoidResponse<OAuthAuthorizeDecisionResultDto>>> DenyAuthorize(
        [FromBody] DenyOAuthAuthorizeCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpGet("/api/oauth/consents")]
    [Authorize]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<OAuthUserConsentDto>>>> GetMyConsents(
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMyOAuthConsentsQuery(), cancellationToken);

        return Ok(response);
    }

    [HttpDelete("/api/oauth/consents/{clientId}")]
    [Authorize]
    public async Task<ActionResult<VoidResponse>> RevokeConsent(
        string clientId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new RevokeOAuthConsentCommand(clientId), cancellationToken);

        return Ok(response);
    }
}
