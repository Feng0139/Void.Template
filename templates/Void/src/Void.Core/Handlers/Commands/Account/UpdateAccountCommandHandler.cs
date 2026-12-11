using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class UpdateAccountCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<UpdateAccountCommand, VoidResponse<AccountSummaryDto>>
{
    public async ValueTask<VoidResponse<AccountSummaryDto>> Handle(
        UpdateAccountCommand command, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.UpdateAccountAsync(command, cancellationToken);

        return VoidResponse<AccountSummaryDto>.Ok(result);
    }
}
