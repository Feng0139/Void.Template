using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record RevokeAccountApiKeyCommand(
    Guid AccountId,
    Guid ApiKeyId)
    : ICommand<VoidResponse>;
