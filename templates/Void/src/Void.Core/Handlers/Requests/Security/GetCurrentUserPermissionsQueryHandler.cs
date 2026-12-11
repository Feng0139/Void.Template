using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetCurrentUserPermissionsQueryHandler(ISecurityService securityService)
    : IQueryHandler<GetCurrentUserPermissionsQuery, VoidResponse<CurrentUserPermissionsDto>>
{
    public async ValueTask<VoidResponse<CurrentUserPermissionsDto>> Handle(
        GetCurrentUserPermissionsQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<CurrentUserPermissionsDto>.Ok(await securityService.GetCurrentUserPermissionsAsync(cancellationToken));
    }
}
