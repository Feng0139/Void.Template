using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetMenuListQueryHandler(IMenuService menuService)
    : IQueryHandler<GetMenuListQuery, VoidResponse<IReadOnlyList<MenuDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<MenuDto>>> Handle(
        GetMenuListQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<MenuDto>>.Ok(await menuService.GetListAsync(query, cancellationToken));
    }
}
