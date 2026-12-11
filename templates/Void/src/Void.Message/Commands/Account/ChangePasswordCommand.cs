using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

public sealed record ChangePasswordCommand(
    string CurrentPassword,
    string NewPassword)
    : ICommand<VoidResponse>;
