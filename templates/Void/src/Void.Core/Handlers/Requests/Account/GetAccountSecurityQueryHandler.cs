using Mediator;
using Void.Core.Services.Account;
using Void.Message.Dto.Account;
using Void.Message.Requests.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Account;

public sealed class GetAccountSecurityQueryHandler(IAccountManagementService accountManagementService)
    : IQueryHandler<GetAccountSecurityQuery, VoidResponse<AccountSecurityDto>>
{
    public async ValueTask<VoidResponse<AccountSecurityDto>> Handle(
        GetAccountSecurityQuery query, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.GetAccountSecurityAsync(query, cancellationToken);

        return VoidResponse<AccountSecurityDto>.Ok(result);
    }
}
