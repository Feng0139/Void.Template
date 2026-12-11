using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class CreateAccountCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<CreateAccountCommand, VoidResponse<AccountCreatedDto>>
{
    public async ValueTask<VoidResponse<AccountCreatedDto>> Handle(
        CreateAccountCommand command, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.CreateAccountAsync(command, cancellationToken);

        return VoidResponse<AccountCreatedDto>.Ok(result);
    }
}
