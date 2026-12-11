using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Responses;

namespace Void.Message.Commands.ApiKey;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record RevokeSystemApiKeyCommand(Guid Id)
    : ICommand<VoidResponse>;
