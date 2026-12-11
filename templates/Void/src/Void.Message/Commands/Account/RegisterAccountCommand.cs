using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

public sealed record RegisterAccountCommand(
    string UserName,
    string Password,
    string? Email = null)
    : ICommand<VoidResponse<UserAccountDto>>;
