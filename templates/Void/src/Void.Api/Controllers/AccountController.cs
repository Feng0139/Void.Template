using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
//#if (EnableRbacCenter)
using Void.Api.Filters;
//#endif
using Void.Api.OpenApi;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
//#if (EnableRbacCenter)
using Void.Message.Enum.Account;
//#endif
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
//#if (EnableRbacCenter)

    // -------------------------------------------------------------------------
    // Account Management (RBAC Protected)
    // -------------------------------------------------------------------------

    [HttpGet("admin/users")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<PagedResult<AccountSummaryDto>>>> GetUsers(
        [FromQuery] string? keyword = null,
        [FromQuery] AccountStatus? status = null,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var response = await mediator.Send(
            new GetAccountListQuery(keyword, status, pageIndex, pageSize), cancellationToken);

        return Ok(response);
    }

    [HttpGet("admin/users/{id:guid}/security")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<AccountSecurityDto>>> GetUserSecurity(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetAccountSecurityQuery(id), cancellationToken);

        return Ok(response);
    }

    [HttpPost("admin/users")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<AccountCreatedDto>>> CreateUser(
        [FromBody] CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPut("admin/users/{id:guid}")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<AccountSummaryDto>>> UpdateUser(
        Guid id, [FromBody] UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { AccountId = id }, cancellationToken);

        return Ok(response);
    }

    [HttpPut("admin/users/{id:guid}/status")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<AccountSummaryDto>>> UpdateUserStatus(
        Guid id, [FromBody] UpdateAccountStatusCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { AccountId = id }, cancellationToken);

        return Ok(response);
    }

    [HttpPost("admin/users/{id:guid}/reset-password")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<ResetAccountPasswordResultDto>>> ResetUserPassword(
        Guid id, [FromBody] ResetAccountPasswordCommand? command = null, CancellationToken cancellationToken = default)
    {
        var effectiveCommand = (command ?? new ResetAccountPasswordCommand(id)) with { AccountId = id };
        var response = await mediator.Send(effectiveCommand, cancellationToken);

        return Ok(response);
    }
//#if (EnableTwoFactorCenter)

    [HttpPost("admin/users/{id:guid}/reset-two-factor")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<RevokeAccountSessionsResultDto>>> ResetUserTwoFactor(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new ResetAccountTwoFactorCommand(id), cancellationToken);

        return Ok(response);
    }
//#endif

    [HttpPost("admin/users/{id:guid}/revoke-sessions")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse<RevokeAccountSessionsResultDto>>> RevokeUserSessions(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new RevokeAccountSessionsCommand(id), cancellationToken);

        return Ok(response);
    }

    [HttpPost("admin/users/{id:guid}/api-keys/{apiKeyId:guid}/revoke")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse>> RevokeUserApiKey(
        Guid id, Guid apiKeyId, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new RevokeAccountApiKeyCommand(id, apiKeyId), cancellationToken);

        return Ok(response);
    }
//#if (EnableOAuthClient)

    [HttpDelete("admin/users/{id:guid}/oauth/{provider}")]
    [Authorize]
    [Security]
    public async Task<ActionResult<VoidResponse>> UnlinkUserOAuth(
        Guid id, string provider, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new UnlinkAccountOAuthCommand(id, provider), cancellationToken);

        return Ok(response);
    }
//#endif
//#endif
}
