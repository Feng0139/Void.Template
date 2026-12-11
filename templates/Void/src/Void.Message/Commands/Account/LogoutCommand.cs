using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

public sealed record LogoutCommand(string RefreshToken)
    : ICommand<VoidResponse>;
