using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record UnlinkAccountOAuthCommand(
    Guid AccountId,
    string Provider)
    : ICommand<VoidResponse>;
