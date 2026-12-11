using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Void.Api.Authentication.Jwt;
using Void.Api.OpenApi;
using Void.Message.Commands.OAuthServer;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;
using Void.Message.Responses;

namespace Void.Api.Controllers;

/// <summary>
/// OAuth client management endpoints. Enforces owner isolation (CreatedBy == current user).
/// </summary>
[ApiController]
[Route("api/oauth/clients")]
[Authorize]
[TokenIssuingEndpoint]
[OpenApiTagOrder(6)]
public sealed class OAuthClientController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<VoidResponse<IReadOnlyList<OAuthClientDto>>>> GetMine(
        CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMyOAuthClientsQuery(), cancellationToken);

        return Ok(response);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VoidResponse<OAuthClientDto>>> GetMineById(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new GetMyOAuthClientByIdQuery(id), cancellationToken);

        return Ok(response);
    }

    [HttpPost]
    public async Task<ActionResult<VoidResponse<OAuthClientCreatedDto>>> Create(
        [FromBody] CreateOAuthClientCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command, cancellationToken);

        return Ok(response);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<VoidResponse<OAuthClientDto>>> UpdateMine(
        Guid id, [FromBody] UpdateOAuthClientCommand command, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(command with { Id = id }, cancellationToken);

        return Ok(response);
    }

    [HttpPost("{id:guid}/rotate-secret")]
    public async Task<ActionResult<VoidResponse<OAuthClientSecretDto>>> RotateMySecret(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new RotateOAuthClientSecretCommand(id), cancellationToken);

        return Ok(response);
    }

    [HttpDelete("{id:guid}")]
    public async Task<ActionResult<VoidResponse>> DeleteMine(
        Guid id, CancellationToken cancellationToken)
    {
        var response = await mediator.Send(new DeleteOAuthClientCommand(id), cancellationToken);

        return Ok(response);
    }
}
