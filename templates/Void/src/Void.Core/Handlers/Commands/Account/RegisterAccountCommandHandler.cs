using Mediator;
using Void.Core.Mappings;
using Void.Core.Services.Account;
using Void.Message.Commands.Account;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Commands.Account;

public sealed class RegisterAccountCommandHandler(IAccountService accountService)
    : ICommandHandler<RegisterAccountCommand, VoidResponse<UserAccountDto>>
{
    public async ValueTask<VoidResponse<UserAccountDto>> Handle(
        RegisterAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await accountService.RegisterAsync(command, cancellationToken);

        return VoidResponse<UserAccountDto>.Ok(AccountMapper.ToDto(account));
    }
}
