using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
//#if (EnableApiKey)
using Void.Api.Authentication;
//#endif
//#if (IncludeRBAC)
using Void.Api.Filters;
//#endif
using Void.Api.OpenApi;
using Void.Api.Authentication.Jwt;
//#if (IncludeRBAC)
using Void.Message.Attributes;
//#endif
using Void.Message.Commands.OAuth;
using Void.Message.Dto.Account;
using Void.Message.Dto.OAuth;
using Void.Message.Enum.Identity;
using Void.Message.Requests.OAuth;
using Void.Message.Responses;

namespace Void.Api.Controllers;

[ApiController]
[Route("api/auth/oauth")]
[OpenApiTagOrder(3)]
public sealed class OAuthController(IMediator mediator) : ControllerBase
{
    [HttpGet("{provider}/authorize")]
    [AllowAnonymous]
    public async Task<ActionResult<VoidResponse<OAuthAuthorizationResult>>> Authorize(
        string provider, [FromQuery] OAuthFlowQuery query, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new OAuthAuthorizeCommand(provider, query.Flow), cancellationToken);

        return Ok(response);
    }

    [HttpGet("{provider}/callback")]
    [AllowAnonymous]
    [TokenIssuingEndpoint]
    public async Task<ActionResult<VoidResponse<OAuthCallbackResult>>> Callback(
        string provider, [FromQuery] string code, [FromQuery] string state,
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new OAuthCallbackCommand(provider, code, state), cancellationToken);

        return Ok(response);
    }

    [HttpPost("exchange")]
    [AllowAnonymous]
    [TokenIssuingEndpoint]
    public async Task<ActionResult<VoidResponse<AuthTokenDto>>> Exchange(
        [FromBody] OAuthExchangeCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<VoidResponse<UserAccountDto>>> Register(
        [FromBody] OAuthRegisterCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("bind")]
    [Authorize]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public async Task<ActionResult<VoidResponse>> Bind(
        [FromBody] OAuthBindCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("{provider}")]
    [Authorize]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public async Task<ActionResult<VoidResponse>> Unlink(
        string provider, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new OAuthUnlinkCommand(provider), cancellationToken);

        return Ok(response);
    }

    [HttpGet("bindings")]
    [Authorize]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public async Task<ActionResult<VoidResponse<IReadOnlyList<OAuthBindingDto>>>> GetMyBindings(
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMyOAuthBindingsQuery(), cancellationToken);

        return Ok(response);
    }

//#if (EnableApiKey)
    // -------------------------------------------------------------------------
    // Internal Microservice Integration (System API Key only)
    // -------------------------------------------------------------------------

    [HttpGet("internal/users/{accountId:guid}/bindings/{provider}")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse<OAuthBindingIdentityDto>>> GetUserBinding(
        Guid accountId, string provider, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new GetUserOAuthBindingQuery(accountId, provider), cancellationToken);

        return Ok(response);
    }

    [HttpPost("internal/users/{accountId:guid}/bindings/{provider}/token")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse<OAuthProviderTokenDto>>> GetProviderToken(
        Guid accountId, string provider, [FromQuery] bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        var response = await mediator.Send(
            new GetOAuthProviderTokenCommand(accountId, provider, forceRefresh), cancellationToken);

        return Ok(response);
    }

    [HttpGet("internal/bindings/{provider}")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse<OAuthBindingIdentityDto>>> ResolveBinding(
        string provider, [FromQuery] string providerUserId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new ResolveOAuthBindingQuery(provider, providerUserId), cancellationToken);

        return Ok(response);
    }
//#endif
}

public sealed record OAuthFlowQuery(OAuthFlow Flow);
