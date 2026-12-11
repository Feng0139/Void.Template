using Mediator;
using Void.Message.Dto.Account;
using Void.Message.Responses;

namespace Void.Message.Requests.Account;

public sealed record GetAccountSecurityQuery(Guid AccountId)
    : IQuery<VoidResponse<AccountSecurityDto>>;
