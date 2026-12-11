using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.OpenApi;
using Void.Api.Authentication.Jwt;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Api.Controllers;

[ApiController]
[Route("api/auth")]
[OpenApiTagOrder(1)]
public sealed class AuthController(IMediator mediator) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [TokenIssuingEndpoint]
    public async Task<ActionResult<VoidResponse<AuthTokenDto>>> Login(
        [FromBody] LoginCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [TokenIssuingEndpoint]
    public async Task<ActionResult<VoidResponse<AuthTokenDto>>> Refresh(
        [FromBody] RefreshTokenCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<VoidResponse>> Logout(
        [FromBody] LogoutCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }
}
