using Mediator;
using Void.Core.Services.Security;
using Void.Message.Commands.Security;
using Void.Message.Dto.Security;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Security;

public sealed class CreateMenuCommandHandler(IMenuService menuService)
    : ICommandHandler<CreateMenuCommand, VoidResponse<MenuDto>>
{
    public async ValueTask<VoidResponse<MenuDto>> Handle(
        CreateMenuCommand command, CancellationToken cancellationToken)
    {
        return VoidResponse<MenuDto>.Ok(await menuService.CreateAsync(command, cancellationToken));
    }
}
