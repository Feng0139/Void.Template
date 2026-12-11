using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.Authentication.Jwt;
using Void.Api.OpenApi;
//#if (IncludeRBAC)
using Void.Message.Attributes;
//#endif
using Void.Message.Commands.TwoFactor;
using Void.Message.Dto.Account;
using Void.Message.Dto.TwoFactor;
using Void.Message.Requests.TwoFactor;
using Void.Message.Responses;

namespace Void.Api.Controllers;

[ApiController]
[Route("api/auth/two-factor")]
[Authorize]
//#if (IncludeRBAC)
[SkipPermissionCheck]
//#endif
[OpenApiTagOrder(2)]
public sealed class TwoFactorController(IMediator mediator) : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult<VoidResponse<TwoFactorStatusDto>>> GetStatus(CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetTwoFactorStatusQuery(), cancellationToken);

        return Ok(response);
    }

    [HttpPost("setup")]
    public async Task<ActionResult<VoidResponse<TwoFactorSetupDto>>> Setup(
        [FromBody] SetupTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("enable")]
    public async Task<ActionResult<VoidResponse<TwoFactorRecoveryCodesDto>>> Enable(
        [FromBody] EnableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("disable")]
    public async Task<ActionResult<VoidResponse>> Disable(
        [FromBody] DisableTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("recovery-codes/regenerate")]
    public async Task<ActionResult<VoidResponse<TwoFactorRecoveryCodesDto>>> RegenerateRecoveryCodes(
        [FromBody] RegenerateTwoFactorRecoveryCodesCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("verify")]
    [TokenIssuingEndpoint]
    public async Task<ActionResult<VoidResponse<AuthTokenDto>>> Verify(
        [FromBody] VerifyTwoFactorCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }
}
