using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class UpdateMenuCommandHandler(IMenuService menuService)
    : ICommandHandler<UpdateMenuCommand, VoidResponse<MenuDto>>
{
    public async ValueTask<VoidResponse<MenuDto>> Handle(
        UpdateMenuCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<MenuDto>.Ok(await menuService.UpdateAsync(command, cancellationToken));
    }
}
