using Mediator;
using Void.Core.Services.Account;
using Void.Message.Dto.Account;
using Void.Message.Requests.Account;
using Void.Message.Responses;

namespace Void.Core.Handlers.Requests.Account;

public sealed class GetAccountListQueryHandler(IAccountManagementService accountManagementService)
    : IQueryHandler<GetAccountListQuery, VoidResponse<PagedResult<AccountSummaryDto>>>
{
    public async ValueTask<VoidResponse<PagedResult<AccountSummaryDto>>> Handle(
        GetAccountListQuery query, CancellationToken cancellationToken)
    {
        var result = await accountManagementService.GetAccountsAsync(query, cancellationToken);

        return VoidResponse<PagedResult<AccountSummaryDto>>.Ok(result);
    }
}
