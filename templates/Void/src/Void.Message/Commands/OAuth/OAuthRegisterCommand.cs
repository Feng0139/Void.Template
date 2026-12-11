using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.OAuth;

public sealed record OAuthRegisterCommand(
    string RegistrationCode,
    string UserName,
    string? Email = null)
    : ICommand<VoidResponse<UserAccountDto>>;
