using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetMenuTreeQueryHandler(IMenuService menuService)
    : IQueryHandler<GetMenuTreeQuery, VoidResponse<IReadOnlyList<MenuTreeNodeDto>>>
{
    public async ValueTask<VoidResponse<IReadOnlyList<MenuTreeNodeDto>>> Handle(
        GetMenuTreeQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<IReadOnlyList<MenuTreeNodeDto>>.Ok(await menuService.GetTreeAsync(query, cancellationToken));
    }
}
