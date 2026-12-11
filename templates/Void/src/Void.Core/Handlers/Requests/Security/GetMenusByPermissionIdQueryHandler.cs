using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetMenusByPermissionIdQueryHandler(IPermissionService permissionService)
    : IQueryHandler<GetMenusByPermissionIdQuery, VoidResponse<IReadOnlyList<MenuDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<MenuDto>>> Handle(
        GetMenusByPermissionIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<MenuDto>>.Ok(await permissionService.GetMenusByPermissionIdAsync(query.PermissionId, cancellationToken));
    }
}
