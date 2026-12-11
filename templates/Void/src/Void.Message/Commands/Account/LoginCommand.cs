using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

public sealed record LoginCommand(
    string Login,
    string Password)
    : ICommand<VoidResponse<AuthTokenDto>>;
