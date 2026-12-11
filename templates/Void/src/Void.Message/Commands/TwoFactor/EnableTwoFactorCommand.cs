using Mediator;
using Void.Message.Dto.TwoFactor;
using Void.Message.Responses;

namespace Void.Message.Commands.TwoFactor;

public sealed record EnableTwoFactorCommand(string Code)
    : ICommand<VoidResponse<TwoFactorRecoveryCodesDto>>;
