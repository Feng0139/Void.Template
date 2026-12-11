using Mediator;
using Void.Core.Services.OAuth;
using Void.Message.Dto.OAuthServer;
using Void.Message.Requests.OAuthServer;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.OAuthServer;

public sealed class GetMyOAuthClientsQueryHandler(IOAuthAppService clientService)
    : IQueryHandler<GetMyOAuthClientsQuery, VoidResponse<IReadOnlyList<OAuthClientDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<OAuthClientDto>>> Handle(
        GetMyOAuthClientsQuery query, CancellationToken cancellationToken)
    {
        var result = await clientService.GetMineAsync(cancellationToken);

        return VoidResponse<IReadOnlyList<OAuthClientDto>>.Ok(result);
    }
}
