using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.OpenApi;
using Void.Api.Authentication.Jwt;
using Void.Message.Commands.OAuth;
using Void.Message.Dto.Account;
using Void.Message.Dto.OAuth;
using Void.Message.Enum.Identity;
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
    public async Task<ActionResult<VoidResponse>> Bind(
        [FromBody] OAuthBindCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpDelete("{provider}")]
    [Authorize]
    public async Task<ActionResult<VoidResponse>> Unlink(
        string provider, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(
            new OAuthUnlinkCommand(provider), cancellationToken);

        return Ok(response);
    }
}

public sealed record OAuthFlowQuery(OAuthFlow Flow);
