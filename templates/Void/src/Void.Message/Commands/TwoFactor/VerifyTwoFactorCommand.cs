using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.TwoFactor;

public sealed record VerifyTwoFactorCommand(string Code)
    : ICommand<VoidResponse<AuthTokenDto>>;
