using Mediator;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class UpdateAccountStatusCommandHandler(IAccountManagementService accountManagementService)
    : ICommandHandler<UpdateAccountStatusCommand, VoidResponse<AccountSummaryDto>>
{
    public async ValueTask<VoidResponse<AccountSummaryDto>> Handle(
        UpdateAccountStatusCommand command, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.UpdateStatusAsync(command, cancellationToken);

        return VoidResponse<AccountSummaryDto>.Ok(result);
    }
}
