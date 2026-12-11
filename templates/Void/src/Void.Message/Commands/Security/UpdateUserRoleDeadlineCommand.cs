using Mediator;
using Void.Message.Responses;

namespace Void.Message.Commands.Security;

public sealed record UpdateUserRoleDeadlineCommand(
    Guid AccountId,
    Guid RoleId,
    DateTimeOffset? Deadline)
    : ICommand<VoidResponse>;
