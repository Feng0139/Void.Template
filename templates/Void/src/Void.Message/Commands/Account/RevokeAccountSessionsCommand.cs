using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record RevokeAccountSessionsCommand(Guid AccountId)
    : ICommand<VoidResponse<RevokeAccountSessionsResultDto>>;
