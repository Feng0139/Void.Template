using Mediator;
using Void.Core.Services.Security;
using Void.Message.Dto.Security;
using Void.Message.Requests.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Security;

public sealed class GetMenuByIdQueryHandler(IMenuService menuService)
    : IQueryHandler<GetMenuByIdQuery, VoidResponse<MenuDto>>
{
    public async ValueTask<VoidResponse<MenuDto>> Handle(
        GetMenuByIdQuery query, CancellationToken cancellationToken)
    {
        return VoidResponse<MenuDto>.Ok(await menuService.GetByIdAsync(query.Id, cancellationToken));
    }
}
