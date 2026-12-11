using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;
using Void.Message.Responses;

namespace Void.Message.Requests.Account;

public sealed record GetAccountListQuery(
    string? Keyword = null,
    AccountStatus? Status = null,
    int PageIndex = 1,
    int PageSize = 20)
    : IQuery<VoidResponse<PagedResult<AccountSummaryDto>>>;
