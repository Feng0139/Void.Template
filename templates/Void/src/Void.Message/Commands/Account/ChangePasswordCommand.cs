using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record ChangePasswordCommand(
    string CurrentPassword,
    string NewPassword)
    : ICommand<VoidResponse>;
