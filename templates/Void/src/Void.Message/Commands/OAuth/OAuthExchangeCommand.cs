using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

public sealed record OAuthExchangeCommand(string Code)
    : ICommand<VoidResponse<AuthTokenDto>>;
