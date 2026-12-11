using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetEndpointListQueryHandler(IEndpointService endpointService)
    : IQueryHandler<GetEndpointListQuery, VoidResponse<IReadOnlyList<EndpointDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<EndpointDto>>> Handle(
        GetEndpointListQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<EndpointDto>>.Ok(
            await endpointService.GetEndpointListAsync(query.ServiceName, cancellationToken));
    }
}
