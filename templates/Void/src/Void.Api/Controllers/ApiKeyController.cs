using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.Authentication;
//#if (IncludeRBAC)
using Void.Api.Filters;
//#endif
using Void.Api.OpenApi;
//#if (IncludeRBAC)
using Void.Message.Attributes;
//#endif
using Void.Message.Commands.ApiKey;
using Void.Message.Dto.ApiKey;
using Void.Message.Requests.ApiKey;
using Void.Message.Responses;

namespace Void.Api.Controllers;

[ApiController]
[Route("api/api-keys")]
[Authorize]
[OpenApiTagOrder(8)]
public sealed class ApiKeyController(IMediator mediator) : ControllerBase
{
    // -------------------------------------------------------------------------
    // System API Keys (Admin / RBAC Protected)
    // -------------------------------------------------------------------------

    [HttpGet("system")]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse<IReadOnlyList<SystemApiKeyDto>>>> GetSystemKeys(
        [FromQuery] bool includeRevoked = false, CancellationToken cancellationToken = default)
    {
        var response = await mediator.Send(new GetSystemApiKeysQuery(includeRevoked), cancellationToken);

        return Ok(response);
    }

    [HttpPost("system")]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse<SystemApiKeyCreatedDto>>> CreateSystemKey(
        [FromBody] CreateSystemApiKeyCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("system/{id:guid}/revoke")]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse>> RevokeSystemKey(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new RevokeSystemApiKeyCommand(id), cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // User API Keys (Current Account Self-Service)
    // -------------------------------------------------------------------------

    [HttpGet("me")]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public async Task<ActionResult<VoidResponse<IReadOnlyList<UserApiKeyDto>>>> GetMyKeys(
        [FromQuery] bool includeRevoked = false, CancellationToken cancellationToken = default)
    {
        var response = await mediator.Send(new GetMyApiKeysQuery(includeRevoked), cancellationToken);

        return Ok(response);
    }

    [HttpPost("me")]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public async Task<ActionResult<VoidResponse<UserApiKeyCreatedDto>>> CreateMyKey(
        [FromBody] CreateMyApiKeyCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPost("me/{id:guid}/revoke")]
//#if (IncludeRBAC)
    [SkipPermissionCheck]
//#endif
    public async Task<ActionResult<VoidResponse>> RevokeMyKey(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new RevokeMyApiKeyCommand(id), cancellationToken);

        return Ok(response);
    }

    // -------------------------------------------------------------------------
    // Internal Microservice Integration (System API Key only)
    // -------------------------------------------------------------------------

    [HttpPost("internal/verify")]
    [Authorize(Policy = ApiAuthenticationDefaults.SystemApiKeyPolicy)]
//#if (IncludeRBAC)
    [Security]
//#endif
    public async Task<ActionResult<VoidResponse<ApiKeyVerificationResultDto>>> VerifyApiKey(
        [FromBody] VerifyApiKeyQuery query, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(query, cancellationToken);

        return Ok(response);
    }
}
