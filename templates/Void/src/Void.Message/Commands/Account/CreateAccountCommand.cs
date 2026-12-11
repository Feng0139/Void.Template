using Mediator;
//#if (IncludeTwoFactor)
using Void.Message.Attributes;
//#endif
using Void.Message.Dto.Account;
using Void.Message.Enum.Account;
using Void.Message.Responses;

namespace Void.Message.Commands.Account;

public sealed record CreateAccountRoleAssignment(
    Guid RoleId,
    DateTimeOffset? Deadline = null);

//#if (IncludeTwoFactor)
[RequireTwoFactor]
//#endif
public sealed record CreateAccountCommand(
    string UserName,
    string? Email = null,
    string? Password = null,
    AccountStatus Status = AccountStatus.Active,
    IReadOnlyList<CreateAccountRoleAssignment>? Roles = null)
    : ICommand<VoidResponse<AccountCreatedDto>>;
