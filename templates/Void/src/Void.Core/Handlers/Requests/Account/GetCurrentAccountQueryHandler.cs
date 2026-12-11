using Mediator;
using Void.Core.Exceptions;
using Void.Core.Mappings;
using Void.Core.Services.Account;
using Void.Core.Services.Identity;
using Void.Message.Dto.Account;
using Void.Message.Requests.Account;
using Void.Message.Responses;
using Microsoft.Extensions.Localization;
using Void.Core.Extensions;
using Void.Core.Resources;

namespace Void.Core.Handlers.Requests.Account;

public sealed class GetCurrentAccountQueryHandler(
    IAccountService accountService,
    ICurrentUser currentUser,
    IStringLocalizer<ErrorMessages> localizer)
    : IQueryHandler<GetCurrentAccountQuery, VoidResponse<UserAccountDto>>
{
    public async ValueTask<VoidResponse<UserAccountDto>> Handle(
        GetCurrentAccountQuery query, CancellationToken cancellationToken)
    {
        var accountId = currentUser.Id
            ?? throw new AuthenticationException(localizer.GetError("AUTH_REQUIRED"), "AUTH_REQUIRED");

        var account = await accountService.FindByIdAsync(accountId, cancellationToken)
            ?? throw new AuthenticationException(localizer.GetError("ACCOUNT_NOT_FOUND"), "ACCOUNT_NOT_FOUND");

        return VoidResponse<UserAccountDto>.Ok(AccountMapper.ToDto(account));
    }
}
