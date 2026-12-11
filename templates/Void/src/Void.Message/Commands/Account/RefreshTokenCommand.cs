using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

public sealed record RefreshTokenCommand(string RefreshToken)
    : ICommand<VoidResponse<AuthTokenDto>>;
