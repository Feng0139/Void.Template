using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuthServer;

public sealed class GetMyOAuthClientByIdQueryHandler(IOAuthAppService clientService)
    : IQueryHandler<GetMyOAuthClientByIdQuery, VoidResponse<OAuthClientDto>>
{
    public async ValueTask<VoidResponse<OAuthClientDto>> Handle(
        GetMyOAuthClientByIdQuery query, CancellationToken cancellationToken)
    {
        var result = await clientService.GetMineByIdAsync(query.Id, cancellationToken);

        return VoidResponse<OAuthClientDto>.Ok(result);
    }
}
