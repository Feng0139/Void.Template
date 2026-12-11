using Mediator;
using Void.Message.Attributes;
using Void.Message.Responses;

namespace Void.Message.Commands.TwoFactor;

[RequireTwoFactor]
public sealed record DisableTwoFactorCommand(string Password, string Code)
    : ICommand<VoidResponse>;
