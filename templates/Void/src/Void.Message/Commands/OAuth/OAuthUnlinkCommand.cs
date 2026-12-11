using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record OAuthUnlinkCommand(string Provider)
    : ICommand<VoidResponse>;
