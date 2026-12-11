using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record UpdateAccountStatusCommand(
    Guid AccountId,
    AccountStatus Status)
    : ICommand<VoidResponse<AccountSummaryDto>>;
