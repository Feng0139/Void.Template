using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.OpenApi;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Requests.Account;
using Void.Message.Responses;

namespace Void.Api.Controllers;

[ApiController]
[Route("api/account")]
[OpenApiTagOrder(2)]
public sealed class AccountController(IMediator mediator) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<VoidResponse<UserAccountDto>>> Register(
        [FromBody] RegisterAccountCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<VoidResponse<UserAccountDto>>> Me(CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetCurrentAccountQuery(), cancellationToken);

        return Ok(response);
    }

    [HttpPut("password")]
    [Authorize]
    public async Task<ActionResult<VoidResponse>> ChangePassword(
        [FromBody] ChangePasswordCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }
}
