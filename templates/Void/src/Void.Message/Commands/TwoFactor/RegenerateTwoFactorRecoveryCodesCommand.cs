using Mediator;
using Void.Message.Attributes;
using Void.Message.Dto.TwoFactor;
using Void.Message.Responses;

namespace Void.Message.Commands.TwoFactor;

[RequireTwoFactor]
public sealed record RegenerateTwoFactorRecoveryCodesCommand(string Password, string Code)
    : ICommand<VoidResponse<TwoFactorRecoveryCodesDto>>;
